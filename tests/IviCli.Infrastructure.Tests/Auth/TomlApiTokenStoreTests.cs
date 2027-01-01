using System.Collections.Immutable;
using System.IO.Abstractions.TestingHelpers;
using IviCli.Application.Auth;
using IviCli.Domain.Auth;
using IviCli.Infrastructure.Auth;
using IviCli.TestKit;
using Shouldly;

namespace IviCli.Infrastructure.Tests.Auth;

public sealed class TomlApiTokenStoreTests
{
    private const string Path = "/var/lib/ivi-cli/auth/api-tokens.toml";

    private const string Entry =
        "[[token]]\nid = \"a\"\nhash = \"b\"\ncreatedAt = \"2026-01-01T00:00:00Z\"\n";

    [Fact]
    public async Task LoadAsync_returns_Empty_when_file_does_not_exist()
    {
        var fs = new MockFileSystem();
        var store = new TomlApiTokenStore(fs, Path);

        var result = await store.LoadAsync(TestContext.Current.CancellationToken);

        result.ShouldBeOk().ShouldBe(ApiTokenDocument.Empty);
    }

    [Fact]
    public async Task Round_trip_preserves_all_token_fields()
    {
        var fs = new MockFileSystem();
        var store = new TomlApiTokenStore(fs, Path);
        var token = new ApiToken(
            Id: "4f9c2a",
            HashHex: "deadbeef1234deadbeef1234deadbeef1234deadbeef1234deadbeef12341234",
            Label: "lab dashboard",
            CreatedAt: new DateTimeOffset(2026, 5, 27, 12, 0, 0, TimeSpan.Zero),
            LastUsedAt: new DateTimeOffset(2026, 5, 27, 12, 34, 0, TimeSpan.Zero)
        );
        var doc = new ApiTokenDocument(ImmutableArray.Create(token));

        (await store.UpdateAsync(_ => doc, TestContext.Current.CancellationToken)).ShouldBeOk();
        var loaded = (await store.LoadAsync(TestContext.Current.CancellationToken)).ShouldBeOk();

        loaded.Tokens.Length.ShouldBe(1);
        var rt = loaded.Tokens[0];
        rt.Id.ShouldBe(token.Id);
        rt.HashHex.ShouldBe(token.HashHex);
        rt.Label.ShouldBe(token.Label);
        rt.CreatedAt.ShouldBe(token.CreatedAt);
        rt.LastUsedAt.ShouldBe(token.LastUsedAt);
    }

    [Fact]
    public async Task UpdateAsync_creates_parent_directory_if_missing()
    {
        var fs = new MockFileSystem();
        var store = new TomlApiTokenStore(fs, Path);

        (
            await store.UpdateAsync(
                _ => new ApiTokenDocument(
                    ImmutableArray.Create(
                        new ApiToken("abc123", "abc", "label", DateTimeOffset.UnixEpoch, null)
                    )
                ),
                TestContext.Current.CancellationToken
            )
        ).ShouldBeOk();

        fs.File.Exists(Path).ShouldBeTrue();
    }

    [Fact]
    public async Task LoadAsync_after_save_with_null_lastUsedAt_returns_null()
    {
        var fs = new MockFileSystem();
        var store = new TomlApiTokenStore(fs, Path);
        var token = new ApiToken(
            "abc123",
            "hash",
            "no last use",
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            LastUsedAt: null
        );
        await store.UpdateAsync(
            _ => new ApiTokenDocument(ImmutableArray.Create(token)),
            TestContext.Current.CancellationToken
        );

        var loaded = (await store.LoadAsync(TestContext.Current.CancellationToken)).ShouldBeOk();

        loaded.Tokens[0].LastUsedAt.ShouldBeNull();
    }

    [Fact]
    public async Task Round_trip_preserves_scopes_and_expires_at()
    {
        var fs = new MockFileSystem();
        var store = new TomlApiTokenStore(fs, Path);
        var token = new ApiToken(
            Id: "abc123",
            HashHex: "hashhex",
            Label: "scoped",
            CreatedAt: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            LastUsedAt: null,
            Scopes: ImmutableArray.Create("read:devices", "write:scpi"),
            ExpiresAt: new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero)
        );
        await store.UpdateAsync(
            _ => new ApiTokenDocument(ImmutableArray.Create(token)),
            TestContext.Current.CancellationToken
        );

        var loaded = (await store.LoadAsync(TestContext.Current.CancellationToken)).ShouldBeOk();
        var rt = loaded.Tokens[0];
        rt.Scopes.Length.ShouldBe(2);
        rt.Scopes.ShouldContain("read:devices");
        rt.Scopes.ShouldContain("write:scpi");
        rt.ExpiresAt.ShouldBe(token.ExpiresAt);
    }

    [Fact]
    public async Task Load_legacy_token_without_scopes_or_expiry_defaults_to_unrestricted()
    {
        var fs = new MockFileSystem();
        fs.AddFile(
            Path,
            new MockFileData(
                """
                [[token]]
                id = "old123"
                hash = "abc"
                label = "legacy"
                createdAt = "2025-01-01T00:00:00+00:00"
                """
            )
        );
        var store = new TomlApiTokenStore(fs, Path);

        var loaded = (await store.LoadAsync(TestContext.Current.CancellationToken)).ShouldBeOk();

        loaded.Tokens.Length.ShouldBe(1);
        loaded.Tokens[0].Scopes.IsDefaultOrEmpty.ShouldBeTrue();
        loaded.Tokens[0].ExpiresAt.ShouldBeNull();
        // Backward-compat: legacy token grants every scope.
        loaded.Tokens[0].HasScope("anything").ShouldBeTrue();
    }

    /// <summary>
    /// A file somebody edited by hand must not turn a token into "no tokens",
    /// a scoped token into an unrestricted one, or an expiring token into one
    /// that never expires.
    /// </summary>
    [Theory]
    [InlineData("token = 1", "token")]
    [InlineData("token = []", "token")]
    [InlineData("token = [ { id = \"a\", hash = \"b\", createdAt = \"2026-01-01\" } ]", "token")]
    [InlineData("[[tokens]]\nid = \"a\"", "tokens")]
    [InlineData(Entry + "scopes = \"read:devices\"", "scopes")]
    [InlineData(Entry + "scopes = [1]", "scopes")]
    [InlineData(Entry + "scopes = []", "scopes")]
    [InlineData(Entry + "scope = [\"read:devices\"]", "scope")]
    [InlineData(Entry + "expiresAt = 2027-01-01T00:00:00Z", "expiresAt")]
    [InlineData(Entry + "lastUsedAt = 1", "lastUsedAt")]
    [InlineData(Entry + "expiresAt = \"never\"", "expiresAt")]
    [InlineData(Entry + "expiresAt = \"\"", "expiresAt")]
    [InlineData(Entry + "expiresAt = \"2027-01\"", "expiresAt")]
    [InlineData(Entry + "expiresAt = \"23:59:59\"", "expiresAt")]
    [InlineData(
        Entry + "expiresAt = \"2020-01-01T00:00:00Z\"\nexpiresAt = \"2099-01-01T00:00:00Z\"",
        "expiresAt"
    )]
    [InlineData("[[token]]\nhash = \"b\"\ncreatedAt = \"2026-01-01T00:00:00Z\"", "id")]
    [InlineData("[[token]]\nid = \"a\"\ncreatedAt = \"2026-01-01T00:00:00Z\"", "hash")]
    [InlineData("[[token]]\nid = \"a\"\nhash = \"b\"", "createdAt")]
    public async Task A_file_the_store_does_not_understand_is_not_read(string text, string key)
    {
        var fs = new MockFileSystem();
        fs.AddFile(Path, new MockFileData(text));
        var store = new TomlApiTokenStore(fs, Path);

        var loaded = await store.LoadAsync(TestContext.Current.CancellationToken);
        var updated = await store.UpdateAsync(
            document =>
                document.Add(new ApiToken("new", "hash", "", DateTimeOffset.UnixEpoch, null)),
            TestContext.Current.CancellationToken
        );

        loaded
            .ShouldBeError()
            .ShouldBeOfType<ApiTokenStoreReadFailure>()
            .Reason.ShouldMatch($"['.]{key}['`]");
        updated.ShouldBeError().ShouldBeOfType<ApiTokenStoreReadFailure>();
        fs.File.ReadAllText(Path).ShouldBe(text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("# no tokens")]
    public async Task A_file_without_any_entry_holds_no_tokens(string text)
    {
        var fs = new MockFileSystem();
        fs.AddFile(Path, new MockFileData(text));

        var loaded = await new TomlApiTokenStore(fs, Path).LoadAsync(
            TestContext.Current.CancellationToken
        );

        loaded.ShouldBeOk().Tokens.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_read_waits_for_a_program_that_holds_the_file_for_a_moment()
    {
        var fs = new MockFileSystem();
        var file = new MockFileData(Entry) { AllowedFileShare = FileShare.None };
        fs.AddFile(Path, file);

        var loading = new TomlApiTokenStore(fs, Path).LoadAsync(
            TestContext.Current.CancellationToken
        );
        file.AllowedFileShare = FileShare.ReadWrite | FileShare.Delete;

        (await loading).ShouldBeOk().Tokens.Length.ShouldBe(1);
    }

    [Theory]
    [InlineData("2027-01-01T09:00:00.0000000+09:00")]
    [InlineData("2027-01-01T00:00:00+00:00")]
    [InlineData("2027-01-01T00:00:00Z")]
    [InlineData("2027-01-01T00:00:00")]
    public async Task An_instant_without_an_offset_is_utc(string text)
    {
        var fs = new MockFileSystem();
        fs.AddFile(Path, new MockFileData(Entry + $"expiresAt = \"{text}\""));

        var loaded = await new TomlApiTokenStore(fs, Path).LoadAsync(
            TestContext.Current.CancellationToken
        );

        loaded
            .ShouldBeOk()
            .Tokens.Single()
            .ExpiresAt.ShouldBe(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero));
    }

    [Theory]
    [InlineData("caf\uFFFD")]
    [InlineData("half a pair \uD83D")]
    public async Task A_label_the_store_could_not_read_back_is_not_written(string label)
    {
        var fs = new MockFileSystem();
        fs.AddFile(Path, new MockFileData(Entry));
        var store = new TomlApiTokenStore(fs, Path);

        var updated = await store.UpdateAsync(
            document =>
                document.Add(new ApiToken("new", "hash", label, DateTimeOffset.UnixEpoch, null)),
            TestContext.Current.CancellationToken
        );

        updated.ShouldBeError().ShouldBeOfType<ApiTokenStoreWriteFailure>();
        fs.File.ReadAllText(Path).ShouldBe(Entry);
    }
}
