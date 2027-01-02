using System.Collections.Immutable;
using System.IO.Abstractions;
using System.IO.Abstractions.TestingHelpers;
using IviCli.Application.Session;
using IviCli.Domain.Devices;
using IviCli.Domain.Mock;
using IviCli.Domain.Session;
using IviCli.Infrastructure.Session;
using IviCli.TestKit;

namespace IviCli.Infrastructure.Tests.Session;

public class JsonSessionStoreTests
{
    private const string Path = "/var/lib/ivi-cli/session.json";

    [Fact]
    public async Task LoadAsync_WhenFileMissing_ReturnsEmpty()
    {
        // Given
        var fs = new MockFileSystem();
        var store = new JsonSessionStore(fs, Path);

        // When
        var result = await store.LoadAsync(CancellationToken.None);

        // Then
        result.ShouldBeOk().ShouldBe(SessionState.Empty);
    }

    /// <summary>
    /// A session cut off by a crash must not read as "nothing is simulated":
    /// the devices it named would then reach their instruments.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("  \n")]
    [InlineData("null")]
    public async Task A_session_file_without_a_session_is_a_failure(string content)
    {
        var fs = new MockFileSystem();
        fs.AddFile(Path, new MockFileData(content));

        var result = await new JsonSessionStore(fs, Path).LoadAsync(CancellationToken.None);

        result
            .ShouldBeError()
            .ShouldBeOfType<SessionStoreParseFailure>()
            .Reason.ShouldContain(Path);
    }

    [Fact]
    public async Task SaveThenLoad_RoundtripsCurrentDevice()
    {
        // Given
        var fs = new MockFileSystem();
        var store = new JsonSessionStore(fs, Path);
        var state = new SessionState(
            DeviceName.From("psu1").ShouldBeOk(),
            ImmutableDictionary<DeviceName, ScenarioName>.Empty
        );

        // When
        (await store.SaveAsync(state, CancellationToken.None)).ShouldBeOk();
        var loaded = (await store.LoadAsync(CancellationToken.None)).ShouldBeOk();

        // Then
        loaded.CurrentDevice.ShouldNotBeNull();
        loaded.CurrentDevice!.Value.ShouldBe("psu1");
    }

    [Fact]
    public async Task SaveThenLoad_RoundtripsNullCurrentDevice()
    {
        // Given
        var fs = new MockFileSystem();
        var store = new JsonSessionStore(fs, Path);

        // When
        (await store.SaveAsync(SessionState.Empty, CancellationToken.None)).ShouldBeOk();
        var loaded = (await store.LoadAsync(CancellationToken.None)).ShouldBeOk();

        // Then
        loaded.CurrentDevice.ShouldBeNull();
    }

    [Fact]
    public async Task ConcurrentSaves_NeverLoseTheSessionFile()
    {
        // Given: two writers persisting the same binding to one session
        // path, as the mock container's two gateway processes do at startup.
        // A reader that finds the file missing treats it as an empty session,
        // which tears down every live scenario binding — so no interleaving
        // of saves may leave the file absent or a save reporting failure.
        var fs = new System.IO.Abstractions.FileSystem();
        var dir = fs.Path.Combine(
            fs.Path.GetTempPath(),
            "ivi-session-race-" + Guid.NewGuid().ToString("N")
        );
        fs.Directory.CreateDirectory(dir);
        try
        {
            var path = fs.Path.Combine(dir, "session.json");
            var state = new SessionState(
                null,
                ImmutableDictionary<DeviceName, ScenarioName>.Empty.Add(
                    DeviceName.From("mock1").ShouldBeOk(),
                    ScenarioName.From("default").ShouldBeOk()
                )
            );
            var writerA = new JsonSessionStore(fs, path);
            var writerB = new JsonSessionStore(fs, path);

            for (var round = 0; round < 200; round++)
            {
                // When
                var results = await Task.WhenAll(
                    Task.Run(() => writerA.SaveAsync(state, CancellationToken.None)),
                    Task.Run(() => writerB.SaveAsync(state, CancellationToken.None))
                );

                // Then
                results[0].ShouldBeOk();
                results[1].ShouldBeOk();
                var loaded = (await writerA.LoadAsync(CancellationToken.None)).ShouldBeOk();
                loaded.DeviceScenarios.ShouldNotBeEmpty();
            }
        }
        finally
        {
            fs.Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task LoadAsync_WithInvalidJson_ReturnsParseFailure()
    {
        // Given
        var fs = new MockFileSystem(
            new Dictionary<string, MockFileData> { [Path] = new("{not json") }
        );
        var store = new JsonSessionStore(fs, Path);

        // When
        var result = await store.LoadAsync(CancellationToken.None);

        // Then
        result.ShouldBeError().ShouldBeOfType<SessionStoreParseFailure>();
    }

    [Fact]
    public async Task LoadAsync_WithInvalidDeviceName_ReturnsParseFailure()
    {
        // Given
        var fs = new MockFileSystem(
            new Dictionary<string, MockFileData>
            {
                [Path] = new("{\"current_device\":\"Invalid Name!\"}"),
            }
        );
        var store = new JsonSessionStore(fs, Path);

        // When
        var result = await store.LoadAsync(CancellationToken.None);

        // Then
        result.ShouldBeError().ShouldBeOfType<SessionStoreParseFailure>();
    }

    [Fact]
    public async Task LoadAsync_WhenCancelled_Throws()
    {
        // Given
        var fs = new MockFileSystem();
        var store = new JsonSessionStore(fs, Path);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        // When / Then
        await Should.ThrowAsync<OperationCanceledException>(() => store.LoadAsync(cts.Token));
    }

    [Fact]
    public async Task The_simulated_devices_are_known_when_the_session_is_damaged()
    {
        var fs = new MockFileSystem();
        var store = new JsonSessionStore(fs, Path);
        var psu1 = DeviceName.From("psu1").ShouldBeOk();
        var demo = ScenarioName.From("demo").ShouldBeOk();
        (
            await store.SaveAsync(
                SessionState.Empty.BindScenario(psu1, demo),
                CancellationToken.None
            )
        ).ShouldBeOk();
        await fs.File.WriteAllTextAsync(Path, "{broken", CancellationToken.None);

        (await store.LoadSimulatedDevicesAsync(CancellationToken.None)).ShouldBe([psu1]);

        (await store.SaveAsync(SessionState.Empty, CancellationToken.None)).ShouldBeOk();
        (await store.LoadSimulatedDevicesAsync(CancellationToken.None)).ShouldBeEmpty();
    }

    /// <summary>A directory in the place of a file makes writing it fail.</summary>
    [Fact]
    public async Task A_device_whose_deactivation_could_not_be_saved_is_still_known_as_simulated()
    {
        using var home = new TemporaryDirectory();
        var store = new JsonSessionStore(new FileSystem(), home.File("session.json"));
        var psu1 = DeviceName.From("psu1").ShouldBeOk();
        var demo = ScenarioName.From("demo").ShouldBeOk();
        var bound = SessionState.Empty.BindScenario(psu1, demo);
        (await store.SaveAsync(bound, CancellationToken.None)).ShouldBeOk();
        File.Delete(home.File("session.json"));
        Directory.CreateDirectory(home.File("session.json"));

        (await store.SaveAsync(SessionState.Empty, CancellationToken.None))
            .ShouldBeError()
            .ShouldBeOfType<SessionStoreWriteFailure>();

        (await store.LoadSimulatedDevicesAsync(CancellationToken.None)).ShouldBe([psu1]);
    }

    [Fact]
    public async Task Only_a_new_scenario_needs_the_names_to_be_written()
    {
        using var home = new TemporaryDirectory();
        Directory.CreateDirectory(home.File("session.simulated.txt"));
        var store = new JsonSessionStore(new FileSystem(), home.File("session.json"));
        var psu1 = DeviceName.From("psu1").ShouldBeOk();
        var current = SessionState.Empty with { CurrentDevice = psu1 };

        (await store.SaveAsync(current, CancellationToken.None)).ShouldBeOk();
        (
            await store.SaveAsync(
                current.BindScenario(psu1, ScenarioName.From("demo").ShouldBeOk()),
                CancellationToken.None
            )
        ).ShouldBeError();
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("ivicli-");

        public string File(string name) => System.IO.Path.Combine(_directory.FullName, name);

        public void Dispose() => _directory.Delete(recursive: true);
    }
}
