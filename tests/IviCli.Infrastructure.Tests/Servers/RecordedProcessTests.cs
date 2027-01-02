using System.ComponentModel;
using System.Diagnostics;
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

        FoundId(RecordedProcess.Find(entry)).ShouldBe(found ? process.Id : null);
        new OsProcessLiveness().IsAlive(entry).ShouldBe(found);
    }

    [Fact]
    public void An_ended_process_is_not_found()
    {
        var process = new IdleProcess();
        var entry = Entry(process, process.StartedAt);
        process.Dispose();

        RecordedProcess.Find(entry).ShouldBeOfType<EndedProcess>();
    }

    [Fact]
    public void A_recorded_start_identifies_the_writer_after_the_clock_was_set_forward()
    {
        using var process = new IdleProcess();
        var entry = Entry(process, process.StartedAt - TimeSpan.FromHours(1)) with
        {
            ProcessStart = StartOf(process),
        };

        FoundId(RecordedProcess.Find(entry)).ShouldBe(process.Id);
    }

    [Fact]
    public void A_process_with_another_start_is_not_the_writer_whenever_it_started()
    {
        using var process = new IdleProcess();
        var entry = Entry(process, process.StartedAt + TimeSpan.FromSeconds(1)) with
        {
            ProcessStart = "another start",
        };

        RecordedProcess.Find(entry).ShouldBeOfType<EndedProcess>();
    }

    [Fact]
    public void A_process_that_cannot_be_read_and_has_another_name_is_another_program()
    {
        using var process = new IdleProcess();
        var entry = Entry(process, process.StartedAt) with { ProcessStart = "recorded" };

        RecordedProcess.Find(entry, Denied).ShouldBeOfType<EndedProcess>();
        new OsProcessLiveness(Denied).IsAlive(entry).ShouldBeFalse();
    }

    [Fact]
    public void A_process_that_cannot_be_read_and_has_the_name_of_this_program_may_be_the_writer()
    {
        var entry = new ServerProcessEntry(
            ServerName.From("gw").ShouldBeOk(),
            Environment.ProcessId,
            DateTimeOffset.UtcNow,
            "recorded"
        );

        RecordedProcess.Find(entry, Denied).ShouldBeOfType<InaccessibleProcess>();
        new OsProcessLiveness(Denied).IsAlive(entry).ShouldBeTrue();
    }

    private static string Denied(Process process) => throw new Win32Exception(5);

    private static string StartOf(IdleProcess process)
    {
        using var running = Process.GetProcessById(process.Id);
        return ProcessStart.Read(running);
    }

    private static int? FoundId(RecordedProcessLookup lookup)
    {
        using var running = (lookup as RunningProcess)?.Process;
        return running?.Id;
    }

    private static ServerProcessEntry Entry(IdleProcess process, DateTimeOffset startedAt) =>
        new(ServerName.From("gw").ShouldBeOk(), process.Id, startedAt);
}
