using System.ComponentModel;
using IviCli.Infrastructure.Servers;
using Shouldly;

namespace IviCli.Infrastructure.Tests.Servers;

/// <summary>How the start of a process is read from Linux's <c>/proc</c>.</summary>
public sealed class ProcessStartTests
{
    private const string Stat =
        "42 (a (b) c) S 1 42 42 0 -1 4194304 1 2 3 4 5 6 7 8 20 0 1 0 987654 1000 10 0";

    [Fact]
    public void The_start_is_counted_from_the_boot_whatever_the_name_holds() =>
        ProcessStart
            .ReadLinux(42, path =>
                path.EndsWith("stat", StringComparison.Ordinal) ? Stat : "boot-1\n"
            )
            .ShouldBe("987654@boot-1");

    [Fact]
    public void A_running_process_whose_files_may_not_be_read_is_refused() =>
        Should.Throw<Win32Exception>(() =>
            ProcessStart.ReadLinux(Environment.ProcessId, _ =>
                throw new UnauthorizedAccessException()
            )
        );

    [Fact]
    public void A_running_process_whose_files_are_hidden_is_refused() =>
        Should.Throw<Win32Exception>(() =>
            ProcessStart.ReadLinux(Environment.ProcessId, _ => throw new FileNotFoundException())
        );

    [Fact]
    public void A_process_whose_files_are_gone_with_it_has_ended() =>
        Should.Throw<InvalidOperationException>(() =>
            ProcessStart.ReadLinux(int.MaxValue, _ => throw new FileNotFoundException())
        );
}
