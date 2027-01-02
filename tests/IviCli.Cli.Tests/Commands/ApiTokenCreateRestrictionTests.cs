using IviCli.Application.Auth;
using IviCli.Cli.Commands;
using IviCli.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace IviCli.Cli.Tests.Commands;

/// <summary>
/// A restriction the operator asked for and left empty, as an unset shell
/// variable does, never yields a token without that restriction.
/// </summary>
[Collection(ConsoleRedirection.Name)]
public sealed class ApiTokenCreateRestrictionTests
{
    [Theory]
    [InlineData("--scope", "--scope")]
    [InlineData("--scope", "--scope", "")]
    [InlineData("--scope", "--scope", " ")]
    [InlineData("--scope", "--scope", "read:devices", "--scope", "")]
    [InlineData("--expires", "--expires", "")]
    [InlineData("--expires", "--expires", " ")]
    public async Task An_empty_restriction_creates_no_token(string option, params string[] args)
    {
        var store = new FakeApiTokenStore();

        var (exitCode, error) = await Create(store, args);

        exitCode.ShouldBe(ExitCodeMapper.UsageError);
        error.ShouldStartWith($"error: {option}");
        store.Current.Tokens.ShouldBeEmpty();
    }

    /// <summary>
    /// <c>--scope</c> takes every following word, a misspelt option included,
    /// and the token would then lack what that option asked for.
    /// </summary>
    [Theory]
    [InlineData("--expire", "--scope", "read:devices", "--expire", "1d")]
    [InlineData("1d", "--scope", "read:devices", "1d")]
    [InlineData("read:device", "--scope", "read:device")]
    [InlineData("Read:Devices", "--scope", "Read:Devices")]
    public async Task A_word_that_is_no_scope_creates_no_token(string word, params string[] args)
    {
        var store = new FakeApiTokenStore();

        var (exitCode, error) = await Create(store, args);

        exitCode.ShouldBe(ExitCodeMapper.UsageError);
        error.ShouldContain($"'{word}'");
        error.ShouldContain("read:devices, read:servers, read:scenarios, write:scpi");
        store.Current.Tokens.ShouldBeEmpty();
    }

    [Fact]
    public async Task Without_restrictions_the_token_is_unrestricted()
    {
        var store = new FakeApiTokenStore();

        (await Create(store, [])).ExitCode.ShouldBe(ExitCodeMapper.Success);

        var token = store.Current.Tokens.Single();
        token.Scopes.IsDefaultOrEmpty.ShouldBeTrue();
        token.ExpiresAt.ShouldBeNull();
    }

    [Theory]
    [InlineData("--scope", "read:devices", "write:scpi")]
    [InlineData("--scope", "read:devices", "--scope", "write:scpi")]
    public async Task Every_named_scope_is_stored(params string[] args)
    {
        var store = new FakeApiTokenStore();

        (await Create(store, args)).ExitCode.ShouldBe(ExitCodeMapper.Success);

        store.Current.Tokens.Single().Scopes.ShouldBe(["read:devices", "write:scpi"]);
    }

    private static async Task<(int ExitCode, string Error)> Create(
        FakeApiTokenStore store,
        string[] args
    )
    {
        await using var services = new ServiceCollection()
            .AddSingleton<IApiTokenStore>(store)
            .AddSingleton<CreateApiTokenCommandHandler>()
            .BuildServiceProvider();
        var error = new StringWriter();
        var originalOut = Console.Out;
        var originalError = Console.Error;
        Console.SetOut(TextWriter.Null);
        Console.SetError(error);
        try
        {
            var exitCode = await ApiTokenCommand
                .Build(services)
                .Parse(["create", .. args])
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
