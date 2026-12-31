using IviCli.Application.Servers;
using IviCli.Domain.Servers;
using IviCli.Infrastructure.Servers;
using IviCli.TestKit;
using Shouldly;

namespace IviCli.Infrastructure.Tests.Servers;

/// <summary>Which process a record of a running server stands for.</summary>
public sealed class RecordedProcessTests
{
    [Theory]
    [InlineData(1, true)]
    [InlineData(-59, true)]
    [InlineData(-61, false)]
    public void A_process_wrote_the_record_unless_it_started_later(
        int recordedSecondsAfterStart,
        bool found
    )
    {
        using var process = new IdleProcess();
        var entry = Entry(
            process,
            process.StartedAt + TimeSpan.FromSeconds(recordedSecondsAfterStart)
        );

        using var writer = RecordedProcess.Find(entry);

        (writer?.Id).ShouldBe(found ? process.Id : null);
        new OsProcessLiveness().IsAlive(entry).ShouldBe(found);
    }

    [Fact]
    public void An_ended_process_is_not_found()
    {
        var process = new IdleProcess();
        var entry = Entry(process, process.StartedAt);
        process.Dispose();

        RecordedProcess.Find(entry).ShouldBeNull();
    }

    private static ServerProcessEntry Entry(IdleProcess process, DateTimeOffset startedAt) =>
        new(ServerName.From("gw").ShouldBeOk(), process.Id, startedAt);
}
