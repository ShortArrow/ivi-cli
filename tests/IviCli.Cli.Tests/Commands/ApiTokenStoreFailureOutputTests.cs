using IviCli.Application.Auth;
using IviCli.Application.Configuration;
using IviCli.Cli.Commands;
using IviCli.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace IviCli.Cli.Tests.Commands;

/// <summary>
/// Every command that needs the tokens says why they could not be read or
/// written, and ends with the exit code for a configuration failure.
/// </summary>
[Collection(ConsoleRedirection.Name)]
public sealed class ApiTokenStoreFailureOutputTests
{
    private const string Reason = "line 3 is damaged";

    [Theory]
    [InlineData("start")]
    [InlineData("start", "--allow-anonymous")]
    [InlineData("token", "list")]
    [InlineData("token", "create")]
    [InlineData("token", "revoke", "abc")]
    public async Task Tokens_that_cannot_be_read_are_reported_with_the_reason(params string[] args)
    {
        var store = new FakeApiTokenStore();
        store.FailNextLoadWith(Reason);

        var (exitCode, error) = await Run(store, args);

        exitCode.ShouldBe(ExitCodeMapper.ConfigurationError);
        error.ShouldContain($"api token store read failed: {Reason}");
    }

    [Fact]
    public async Task A_token_that_cannot_be_stored_is_reported_with_the_reason()
    {
        var store = new FakeApiTokenStore();
        store.FailNextSaveWith(Reason);

        var (exitCode, error) = await Run(store, ["token", "create"]);

        exitCode.ShouldBe(ExitCodeMapper.ConfigurationError);
        error.ShouldContain($"api token store write failed: {Reason}");
    }

    private static async Task<(int ExitCode, string Error)> Run(
        FakeApiTokenStore store,
        string[] args
    )
    {
        await using var services = new ServiceCollection()
            .AddSingleton<IConfigStore>(new FakeConfigStore())
            .AddSingleton<IApiTokenStore>(store)
            .AddSingleton<CreateApiTokenCommandHandler>()
            .AddSingleton<ListApiTokensQueryHandler>()
            .AddSingleton<RevokeApiTokenCommandHandler>()
            .BuildServiceProvider();
        var error = new StringWriter();
        var originalOut = Console.Out;
        var originalError = Console.Error;
        Console.SetOut(TextWriter.Null);
        Console.SetError(error);
        try
        {
            var exitCode = await ApiCommand
                .Build(services)
                .Parse(args)
                .InvokeAsync(cancellationToken: TestContext.Current.CancellationToken);
            return (exitCode, error.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }
}
