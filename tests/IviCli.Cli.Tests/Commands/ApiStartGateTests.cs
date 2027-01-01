using IviCli.Application.Auth;
using IviCli.Cli.Commands;
using IviCli.Domain;
using IviCli.Domain.Auth;
using IviCli.TestKit;
using Shouldly;

namespace IviCli.Cli.Tests.Commands;

/// <summary>
/// <c>api start</c> lets requests in without a token only when it knows that
/// there is none, or when the operator asked for it.
/// </summary>
public sealed class ApiStartGateTests
{
    private static readonly Result<ApiTokenDocument, ApiTokenStoreError> NoTokens = Result.Success<
        ApiTokenDocument,
        ApiTokenStoreError
    >(ApiTokenDocument.Empty);

    private static readonly Result<ApiTokenDocument, ApiTokenStoreError> OneToken = Result.Success<
        ApiTokenDocument,
        ApiTokenStoreError
    >(
        ApiTokenDocument.Empty.Add(
            new ApiToken("abc123", "hash", "label", DateTimeOffset.UnixEpoch, null)
        )
    );

    private static readonly Result<ApiTokenDocument, ApiTokenStoreError> Unreadable =
        Result.Failure<ApiTokenDocument, ApiTokenStoreError>(
            new ApiTokenStoreReadFailure("damaged")
        );

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    [InlineData(false, true, true)]
    public void Without_tokens_requests_need_none(
        bool isLoopback,
        bool allowAnonymous,
        bool anonymous
    ) => ApiStartGate.Decide(NoTokens, isLoopback, allowAnonymous).ShouldBeOk().ShouldBe(anonymous);

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, false, false)]
    [InlineData(true, true, true)]
    [InlineData(false, true, true)]
    public void With_a_token_requests_need_one_unless_the_operator_opts_out(
        bool isLoopback,
        bool allowAnonymous,
        bool anonymous
    ) => ApiStartGate.Decide(OneToken, isLoopback, allowAnonymous).ShouldBeOk().ShouldBe(anonymous);

    [Fact]
    public void A_non_loopback_start_without_tokens_is_refused_as_a_usage_error() =>
        ApiStartGate
            .Decide(NoTokens, isLoopback: false, allowAnonymous: false)
            .ShouldBeError()
            .ExitCode.ShouldBe(ExitCodeMapper.UsageError);

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void A_start_is_refused_when_the_tokens_cannot_be_read(
        bool isLoopback,
        bool allowAnonymous
    )
    {
        var refusal = ApiStartGate.Decide(Unreadable, isLoopback, allowAnonymous).ShouldBeError();

        refusal.ExitCode.ShouldBe(ExitCodeMapper.ConfigurationError);
        refusal.Message.ShouldContain("damaged");
    }
}
