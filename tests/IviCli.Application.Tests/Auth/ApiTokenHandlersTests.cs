using IviCli.Application.Auth;
using IviCli.Domain.Auth;
using IviCli.TestKit;
using Shouldly;

namespace IviCli.Application.Tests.Auth;

public sealed class ApiTokenHandlersTests
{
    [Fact]
    public async Task Create_mints_token_with_ivicli_pat_prefix_and_persists_hash()
    {
        var store = new FakeApiTokenStore();
        var handler = new CreateApiTokenCommandHandler(store, () =>
            new DateTimeOffset(2026, 5, 27, 12, 0, 0, TimeSpan.Zero)
        );

        var report = (
            await handler.HandleAsync(
                new CreateApiTokenCommand("lab dashboard"),
                TestContext.Current.CancellationToken
            )
        ).ShouldBeOk();

        report.Token.ShouldStartWith("ivicli_pat_");
        report.Stored.Label.ShouldBe("lab dashboard");
        report.Stored.Id.Length.ShouldBe(6);
        report.Stored.HashHex.Length.ShouldBe(64); // SHA-256 hex
        report.Stored.LastUsedAt.ShouldBeNull();
        store.Current.Tokens.Length.ShouldBe(1);
        // The raw token must NOT round-trip — only the hash is stored.
        store
            .Current.Tokens[0]
            .HashHex.ShouldBe(CreateApiTokenCommandHandler.HashHex(report.Token));
    }

    [Fact]
    public async Task Create_with_empty_label_persists_empty_string()
    {
        var store = new FakeApiTokenStore();
        var handler = new CreateApiTokenCommandHandler(store);
        var report = (
            await handler.HandleAsync(
                new CreateApiTokenCommand(""),
                TestContext.Current.CancellationToken
            )
        ).ShouldBeOk();

        report.Stored.Label.ShouldBe("");
    }

    [Fact]
    public async Task Create_truncates_label_to_64_chars()
    {
        var store = new FakeApiTokenStore();
        var handler = new CreateApiTokenCommandHandler(store);
        var report = (
            await handler.HandleAsync(
                new CreateApiTokenCommand(new string('x', 100)),
                TestContext.Current.CancellationToken
            )
        ).ShouldBeOk();

        report.Stored.Label.Length.ShouldBe(64);
    }

    [Theory]
    [InlineData(64, 64)]
    [InlineData(65, 64)]
    public async Task Create_keeps_a_label_up_to_64_chars_and_cuts_one_longer(
        int length,
        int stored
    )
    {
        var store = new FakeApiTokenStore();
        var handler = new CreateApiTokenCommandHandler(store);

        var report = (
            await handler.HandleAsync(
                new CreateApiTokenCommand(new string('x', length)),
                TestContext.Current.CancellationToken
            )
        ).ShouldBeOk();

        report.Stored.Label.ShouldBe(new string('x', stored));
    }

    [Fact]
    public async Task Create_cuts_a_long_label_before_an_emoji_that_does_not_fit()
    {
        var fits = new string('x', 63);

        var report = (
            await new CreateApiTokenCommandHandler(new FakeApiTokenStore()).HandleAsync(
                new CreateApiTokenCommand(fits + "\U0001F600"),
                TestContext.Current.CancellationToken
            )
        ).ShouldBeOk();

        report.Stored.Label.ShouldBe(fits);
    }

    [Fact]
    public async Task Create_surfaces_store_save_failure()
    {
        var store = new FakeApiTokenStore();
        store.FailNextSaveWith("disk full");
        var handler = new CreateApiTokenCommandHandler(store);

        var result = await handler.HandleAsync(
            new CreateApiTokenCommand("x"),
            TestContext.Current.CancellationToken
        );

        result.ShouldBeError().ShouldBeOfType<ApiTokenStoreWriteFailure>();
    }

    [Fact]
    public async Task Revoke_that_cannot_be_written_fails_and_keeps_the_token()
    {
        var store = new FakeApiTokenStore();
        var created = (
            await new CreateApiTokenCommandHandler(store).HandleAsync(
                new CreateApiTokenCommand("x"),
                TestContext.Current.CancellationToken
            )
        ).ShouldBeOk();
        store.FailNextSaveWith("disk full");

        var result = await new RevokeApiTokenCommandHandler(store).HandleAsync(
            new RevokeApiTokenCommand(created.Stored.Id),
            TestContext.Current.CancellationToken
        );

        result.ShouldBeError().ShouldBeOfType<RevokeApiTokenStoreFailure>();
        store.Current.Tokens.ShouldBe([created.Stored]);
    }

    [Fact]
    public async Task Revoke_leaves_no_token_with_the_id()
    {
        var token = new ApiToken("abc123", "one", "", DateTimeOffset.UnixEpoch, null);
        var store = new FakeApiTokenStore(
            ApiTokenDocument
                .Empty.Add(token)
                .Add(token with { Id = "ABC123", HashHex = "two" })
                .Add(token with { Id = "other", HashHex = "three" })
        );

        (
            await new RevokeApiTokenCommandHandler(store).HandleAsync(
                new RevokeApiTokenCommand("abc123"),
                TestContext.Current.CancellationToken
            )
        ).ShouldBeOk();

        store.Current.Tokens.Select(t => t.Id).ShouldBe(["other"]);
    }

    [Fact]
    public async Task List_returns_all_tokens_from_store()
    {
        var store = new FakeApiTokenStore();
        await new CreateApiTokenCommandHandler(store).HandleAsync(
            new CreateApiTokenCommand("a"),
            TestContext.Current.CancellationToken
        );
        await new CreateApiTokenCommandHandler(store).HandleAsync(
            new CreateApiTokenCommand("b"),
            TestContext.Current.CancellationToken
        );

        var listing = (
            await new ListApiTokensQueryHandler(store).HandleAsync(
                new ListApiTokensQuery(),
                TestContext.Current.CancellationToken
            )
        ).ShouldBeOk();

        listing.Length.ShouldBe(2);
        listing.Select(t => t.Label).ShouldBe(["a", "b"]);
    }

    [Fact]
    public async Task Revoke_removes_token_by_id()
    {
        var store = new FakeApiTokenStore();
        var created = (
            await new CreateApiTokenCommandHandler(store).HandleAsync(
                new CreateApiTokenCommand("victim"),
                TestContext.Current.CancellationToken
            )
        ).ShouldBeOk();
        var handler = new RevokeApiTokenCommandHandler(store);

        var revoked = (
            await handler.HandleAsync(
                new RevokeApiTokenCommand(created.Stored.Id),
                TestContext.Current.CancellationToken
            )
        ).ShouldBeOk();

        revoked.Id.ShouldBe(created.Stored.Id);
        store.Current.Tokens.ShouldBeEmpty();
    }

    [Fact]
    public async Task Revoke_unknown_id_returns_RevokeApiTokenUnknown()
    {
        var store = new FakeApiTokenStore();
        var handler = new RevokeApiTokenCommandHandler(store);

        var result = await handler.HandleAsync(
            new RevokeApiTokenCommand("ffffff"),
            TestContext.Current.CancellationToken
        );

        result.ShouldBeError().ShouldBeOfType<RevokeApiTokenUnknown>();
    }
}
