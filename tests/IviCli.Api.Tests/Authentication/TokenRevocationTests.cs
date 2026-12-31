using System.Net;
using System.Net.Http.Headers;
using IviCli.Api.Authentication;
using IviCli.Application.Audit;
using IviCli.Application.Auth;
using IviCli.Domain;
using IviCli.Domain.Auth;
using IviCli.Domain.Configuration;
using IviCli.TestKit;
using Shouldly;

namespace IviCli.Api.Tests.Authentication;

/// <summary>
/// A request records the last use of its token. That record must never bring
/// back a token, or undo any other change, made since the request began.
/// </summary>
public sealed class TokenRevocationTests
{
    private const string Raw = "ivicli_pat_real";

    [Fact]
    public async Task A_token_revoked_while_its_request_is_served_stays_revoked()
    {
        var store = StoreWith(Token("abc", Raw));
        var revoke = new RevokeApiTokenCommandHandler(store);
        await using var host = await StartAsync(store, onAccepted: async () =>
            (
                await revoke.HandleAsync(new RevokeApiTokenCommand("abc"), CancellationToken.None)
            ).ShouldBeOk()
        );

        (await GetAsync(host)).ShouldBe(HttpStatusCode.OK);

        store.Current.Tokens.ShouldBeEmpty();
        (await GetAsync(host)).ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_token_created_while_another_ones_request_is_served_is_kept()
    {
        var store = StoreWith(Token("abc", Raw));
        var create = new CreateApiTokenCommandHandler(store);
        await using var host = await StartAsync(store, onAccepted: async () =>
            (
                await create.HandleAsync(new CreateApiTokenCommand("new"), CancellationToken.None)
            ).ShouldBeOk()
        );

        (await GetAsync(host)).ShouldBe(HttpStatusCode.OK);

        store.Current.Tokens.Select(t => t.Label).ShouldBe(["abc", "new"]);
    }

    [Fact]
    public async Task An_accepted_request_records_the_use()
    {
        var store = StoreWith(Token("abc", Raw));
        await using var host = await StartAsync(store);

        (await GetAsync(host)).ShouldBe(HttpStatusCode.OK);

        store.Current.Tokens.Single().LastUsedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task The_use_of_each_token_is_recorded()
    {
        const string otherRaw = "ivicli_pat_other";
        var store = new FakeApiTokenStore(
            ApiTokenDocument.Empty.Add(Token("abc", Raw)).Add(Token("other", otherRaw))
        );
        await using var host = await StartAsync(store);

        (await GetAsync(host)).ShouldBe(HttpStatusCode.OK);
        (await GetAsync(host, otherRaw)).ShouldBe(HttpStatusCode.OK);

        store.Current.Tokens.ShouldAllBe(t => t.LastUsedAt != null);
    }

    [Fact]
    public async Task Requests_do_not_pile_up_attempts_when_the_use_cannot_be_recorded()
    {
        var store = new CannotWriteStore(ApiTokenDocument.Empty.Add(Token("abc", Raw)));
        await using var host = await StartAsync(store);

        for (var i = 0; i < 3; i++)
        {
            (await GetAsync(host)).ShouldBe(HttpStatusCode.OK);
        }

        store.Attempts.ShouldBe(1);
    }

    [Fact]
    public async Task No_request_is_served_while_the_tokens_cannot_be_read()
    {
        var store = StoreWith(Token("abc", Raw));
        await using var host = await StartAsync(store);
        store.FailNextLoadWith("damaged");

        (await GetAsync(host)).ShouldBe(HttpStatusCode.Unauthorized);
        (await GetAsync(host)).ShouldBe(HttpStatusCode.OK);
    }

    private static ApiToken Token(string id, string raw) =>
        new(id, CreateApiTokenCommandHandler.HashHex(raw), id, DateTimeOffset.UtcNow, null);

    private static FakeApiTokenStore StoreWith(ApiToken token) =>
        new(ApiTokenDocument.Empty.Add(token));

    private static Task<ApiTestHost> StartAsync(
        IApiTokenStore store,
        Func<Task>? onAccepted = null
    ) =>
        ApiTestHost.StartAsync(
            ConfigDocument.Empty,
            tokenStore: store,
            authOptions: new ApiAuthenticationOptions { IsLoopback = true, AllowAnonymous = false },
            auditLog: new RunsOnceOnAcceptance(onAccepted)
        );

    private static async Task<HttpStatusCode> GetAsync(ApiTestHost host, string raw = Raw)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/v1/devices");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", raw);
        using var response = await host.Client.SendAsync(
            request,
            TestContext.Current.CancellationToken
        );
        return response.StatusCode;
    }

    /// <summary>Holds a document that can be read and not changed.</summary>
    private sealed class CannotWriteStore(ApiTokenDocument document) : IApiTokenStore
    {
        public int Attempts { get; private set; }

        public Task<Result<ApiTokenDocument, ApiTokenStoreError>> LoadAsync(CancellationToken ct) =>
            Task.FromResult(Result.Success<ApiTokenDocument, ApiTokenStoreError>(document));

        public Task<Result<ApiTokenDocument, ApiTokenStoreError>> UpdateAsync(
            Func<ApiTokenDocument, ApiTokenDocument> change,
            CancellationToken ct
        )
        {
            Attempts++;
            return Task.FromResult(
                Result.Failure<ApiTokenDocument, ApiTokenStoreError>(
                    new ApiTokenStoreWriteFailure("read-only")
                )
            );
        }
    }

    /// <summary>
    /// Runs an action once, at the moment the middleware has accepted a token
    /// from the document it read and has not yet recorded the use.
    /// </summary>
    private sealed class RunsOnceOnAcceptance(Func<Task>? action) : IAuditLog
    {
        private Func<Task>? _action = action;

        public Task AppendAsync(AuditEvent ev, CancellationToken ct) =>
            ev is AuthSucceeded && Interlocked.Exchange(ref _action, null) is { } run
                ? run()
                : Task.CompletedTask;
    }
}
