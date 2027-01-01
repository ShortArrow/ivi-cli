namespace IviCli.Api.Authentication;

/// <summary>
/// Decides when the last use of a token is worth recording: at most once a
/// minute for each token, whether or not the record could be written, so that
/// a busy client neither occupies the token file nor piles up attempts.
/// One instance serves one listener.
/// </summary>
public sealed class LastUseThrottle
{
    private static readonly TimeSpan Precision = TimeSpan.FromMinutes(1);

    private readonly Lock _gate = new();
    private readonly Dictionary<string, DateTimeOffset> _taken = [];

    /// <summary>
    /// Returns true, and counts <paramref name="now"/> as taken, when no use
    /// of <paramref name="tokenId"/> was taken within the last minute.
    /// </summary>
    public bool TakeIfDue(string tokenId, DateTimeOffset now)
    {
        lock (_gate)
        {
            if (_taken.TryGetValue(tokenId, out var last) && now - last < Precision)
            {
                return false;
            }
            _taken[tokenId] = now;
            return true;
        }
    }
}
