using System.IO.Abstractions;
using IviCli.Application.Auth;
using IviCli.Domain.Auth;
using IviCli.Infrastructure.Auth;
using IviCli.TestKit;
using Shouldly;

namespace IviCli.Infrastructure.Tests.Auth;

/// <summary>
/// Several processes share one token file: the listener and each
/// <c>api token</c> command. Every store below stands for one of them.
/// </summary>
public sealed class TomlApiTokenStoreConcurrencyTests : IDisposable
{
    private const int Writers = 4;
    private const int TokensPerWriter = 10;

    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("ivicli-tokens-");

    private string TokenFile => Path.Combine(_directory.FullName, "auth", "api-tokens.toml");

    private TomlApiTokenStore NewStore() => new(new FileSystem(), TokenFile);

    public void Dispose() => _directory.Delete(recursive: true);

    [Fact]
    public async Task Tokens_created_at_once_are_all_kept()
    {
        var created = await Task.WhenAll(
            Enumerable.Range(0, Writers).Select(_ => Task.Run(() => CreateTokensAsync(NewStore())))
        );

        var stored = (
            await NewStore().LoadAsync(TestContext.Current.CancellationToken)
        ).ShouldBeOk();
        stored
            .Tokens.Select(t => t.HashHex)
            .ShouldBe(
                created.SelectMany(tokens => tokens).Select(t => t.HashHex),
                ignoreOrder: true
            );
    }

    [Fact]
    public async Task A_reader_never_misses_a_stored_token_during_writes()
    {
        var first = (
            await new CreateApiTokenCommandHandler(NewStore()).HandleAsync(
                new CreateApiTokenCommand("first"),
                TestContext.Current.CancellationToken
            )
        ).ShouldBeOk();
        var writes = Task.Run(() => CreateTokensAsync(NewStore()));
        var reader = NewStore();

        while (!writes.IsCompleted)
        {
            (await reader.LoadAsync(TestContext.Current.CancellationToken))
                .ShouldBeOk()
                .FindByHash(first.Stored.HashHex)
                .ShouldNotBeNull();
        }

        await writes;
    }

    [Fact]
    public async Task A_token_is_revoked_while_another_program_reads_the_file()
    {
        var token = (await CreateTokensAsync(NewStore(), 1)).Single();
        using var reading = new FileStream(
            TokenFile,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete
        );

        (
            await new RevokeApiTokenCommandHandler(NewStore()).HandleAsync(
                new RevokeApiTokenCommand(token.Id),
                TestContext.Current.CancellationToken
            )
        ).ShouldBeOk();

        (await NewStore().LoadAsync(TestContext.Current.CancellationToken))
            .ShouldBeOk()
            .Tokens.ShouldBeEmpty();
    }

    [Fact]
    public async Task What_a_killed_writer_left_behind_is_gone_after_the_next_write()
    {
        await CreateTokensAsync(NewStore(), 1);
        await File.WriteAllTextAsync(
            TokenFile + ".new",
            "left behind",
            TestContext.Current.CancellationToken
        );

        await CreateTokensAsync(NewStore(), 1);

        Directory
            .GetFiles(Path.GetDirectoryName(TokenFile)!)
            .Select(Path.GetFileName)
            .ShouldBe(["api-tokens.toml", "api-tokens.toml.lock"], ignoreOrder: true);
    }

    private static async Task<IReadOnlyList<ApiToken>> CreateTokensAsync(
        IApiTokenStore store,
        int count = TokensPerWriter
    )
    {
        var handler = new CreateApiTokenCommandHandler(store);
        var tokens = new List<ApiToken>();
        for (var i = 0; i < count; i++)
        {
            var report = await handler.HandleAsync(
                new CreateApiTokenCommand($"t{i}"),
                CancellationToken.None
            );
            tokens.Add(report.ShouldBeOk().Stored);
        }
        return tokens;
    }
}
