using System.Collections.Immutable;
using System.Globalization;
using System.IO.Abstractions;
using IviCli.Application.Auth;
using IviCli.Domain;
using IviCli.Domain.Auth;
using IviCli.Infrastructure.IO;
using Tomlyn;
using Tomlyn.Model;
using Tomlyn.Parsing;

namespace IviCli.Infrastructure.Auth;

/// <summary>
/// File-backed <see cref="IApiTokenStore"/>. Persists the document to
/// a single TOML file, replaced in one step under a lock file that every
/// writer takes. Missing file returns
/// <see cref="ApiTokenDocument.Empty"/> — operators have not yet
/// minted any tokens.
/// </summary>
public sealed class TomlApiTokenStore : IApiTokenStore
{
    private static readonly TimeSpan WriterLockTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(10);

    private readonly IFileSystem _fs;
    private readonly string _path;

    /// <summary>Creates a store rooted at <paramref name="path"/>.</summary>
    public TomlApiTokenStore(IFileSystem fs, string path)
    {
        _fs = fs;
        _path = path;
    }

    /// <inheritdoc/>
    public async Task<Result<ApiTokenDocument, ApiTokenStoreError>> LoadAsync(CancellationToken ct)
    {
        try
        {
            var text = await RetryWhileHeldAsync(() => ReadTextAsync(ct), ct);
            return Result.Success<ApiTokenDocument, ApiTokenStoreError>(Read(text));
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return Result.Success<ApiTokenDocument, ApiTokenStoreError>(ApiTokenDocument.Empty);
        }
        catch (Exception ex)
        {
            return Result.Failure<ApiTokenDocument, ApiTokenStoreError>(
                new ApiTokenStoreReadFailure(ex.Message, ex)
            );
        }
    }

    /// <inheritdoc/>
    public async Task<Result<ApiTokenDocument, ApiTokenStoreError>> UpdateAsync(
        Func<ApiTokenDocument, ApiTokenDocument> change,
        CancellationToken ct
    )
    {
        try
        {
            var directory = _fs.Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory) && !_fs.Directory.Exists(directory))
            {
                _fs.Directory.CreateDirectory(directory);
            }
            using var writerLock = await AcquireWriterLockAsync(ct);
            var loaded = await LoadAsync(ct);
            if (
                loaded is not Result<ApiTokenDocument, ApiTokenStoreError>.Ok { Value: var current }
            )
            {
                return loaded;
            }
            var updated = change(current);
            if (!ReferenceEquals(updated, current))
            {
                await ReplaceAsync(ReadableText(updated), ct);
            }
            return Result.Success<ApiTokenDocument, ApiTokenStoreError>(updated);
        }
        catch (Exception ex)
        {
            return Result.Failure<ApiTokenDocument, ApiTokenStoreError>(
                new ApiTokenStoreWriteFailure(ex.Message, ex)
            );
        }
    }

    /// <summary>
    /// Waits until no other writer, in this process or another, holds the
    /// lock file, and takes it. The operating system releases it when the
    /// holder ends, however it ends. The file is left in place: deleting it
    /// would let two writers each hold a lock on a different file.
    /// </summary>
    private async Task<IDisposable> AcquireWriterLockAsync(CancellationToken ct)
    {
        var deadline = Environment.TickCount64 + (long)WriterLockTimeout.TotalMilliseconds;
        while (true)
        {
            try
            {
                return _fs.FileStream.New(
                    _path + ".lock",
                    FileMode.OpenOrCreate,
                    FileAccess.ReadWrite,
                    FileShare.None
                );
            }
            catch (IOException) when (Environment.TickCount64 < deadline)
            {
                await Task.Delay(RetryDelay, ct);
            }
        }
    }

    /// <summary>
    /// Writes <paramref name="text"/> beside the token file and replaces that
    /// file by it. The name beside it is always the same, so that what a killed
    /// writer left there is overwritten; the lock keeps two writers off it.
    /// </summary>
    private async Task ReplaceAsync(string text, CancellationToken ct)
    {
        var next = _path + ".new";
        try
        {
            await RetryWhileHeldAsync(
                async () =>
                {
                    await _fs.File.WriteAllTextAsync(next, text, ct);
                    FileReplacement.Replace(_fs, next, _path);
                    return Unit.Value;
                },
                ct
            );
        }
        catch
        {
            _fs.File.Delete(next);
            throw;
        }
    }

    /// <summary>
    /// Runs <paramref name="access"/>, trying again briefly while another
    /// program holds the token file open; Windows refuses the access then.
    /// </summary>
    private static async Task<T> RetryWhileHeldAsync<T>(Func<Task<T>> access, CancellationToken ct)
    {
        const int Attempts = 20;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await access();
            }
            catch (Exception ex)
                when (attempt < Attempts
                    && ex is IOException or UnauthorizedAccessException
                    && ex is not (FileNotFoundException or DirectoryNotFoundException)
                )
            {
                await Task.Delay(RetryDelay, ct);
            }
        }
    }

    private async Task<string> ReadTextAsync(CancellationToken ct)
    {
        // Without sharing delete, Windows refuses to replace the file while it
        // is read.
        using var stream = _fs.FileStream.New(
            _path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete
        );
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync(ct);
    }

    /// <summary>
    /// Reads only what <see cref="Serialize"/> writes. Anything else is an
    /// error: passing over it would read a token as absent, as unrestricted
    /// or as never expiring, and the next write would drop it.
    /// </summary>
    private static ApiTokenDocument Read(string text)
    {
        // The serializer lets the last of two equal keys win.
        _ = SyntaxParser.ParseStrict(text);
        var model = TomlSerializer.Deserialize<TomlTable>(text, TomlModelContext.Default)
            ?? new TomlTable();
        RefuseOtherKeys(model, "token");
        if (!model.TryGetValue("token", out var raw))
        {
            return ApiTokenDocument.Empty;
        }
        var tables = raw as TomlTableArray ?? throw Unexpected("token");
        return new ApiTokenDocument(tables.Select(ReadToken).ToImmutableArray());
    }

    private static ApiToken ReadToken(TomlTable table)
    {
        RefuseOtherKeys(
            table,
            "id",
            "hash",
            "label",
            "createdAt",
            "lastUsedAt",
            "scopes",
            "expiresAt"
        );
        return new ApiToken(
            Text(table, "id") ?? throw Missing("id"),
            Text(table, "hash") ?? throw Missing("hash"),
            Text(table, "label") ?? "",
            Instant(table, "createdAt") ?? throw Missing("createdAt"),
            Instant(table, "lastUsedAt"),
            Scopes(table),
            Instant(table, "expiresAt")
        );
    }

    private static string? Text(TomlTable table, string key) =>
        table.TryGetValue(key, out var value) ? value as string ?? throw Unexpected(key) : null;

    private static DateTimeOffset? Instant(TomlTable table, string key) =>
        Text(table, key) switch
        {
            null => null,
            var text
                when DateTimeOffset.TryParseExact(
                    text,
                    "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal,
                    out var instant
                ) => instant,
            _ => throw Unexpected(key),
        };

    private static ImmutableArray<string> Scopes(TomlTable table)
    {
        if (!table.TryGetValue("scopes", out var value))
        {
            return ImmutableArray<string>.Empty;
        }
        return value is TomlArray { Count: > 0 } scopes
            ? scopes.Select(s => s as string ?? throw Unexpected("scopes")).ToImmutableArray()
            : throw Unexpected("scopes");
    }

    private static void RefuseOtherKeys(TomlTable table, params string[] known)
    {
        if (table.Keys.FirstOrDefault(key => !known.Contains(key)) is { } other)
        {
            throw new FormatException($"'{other}' is not a known key");
        }
    }

    private static FormatException Unexpected(string key) =>
        new($"'{key}' does not have the form this program writes");

    private static FormatException Missing(string key) => new($"a token has no '{key}'");

    /// <summary>
    /// The text for <paramref name="document"/>, read back before anything is
    /// replaced: TOML has no form for some labels, and one of them would make
    /// every token in the file unreadable.
    /// </summary>
    private static string ReadableText(ApiTokenDocument document)
    {
        var text = Serialize(document);
        _ = Read(text);
        return text;
    }

    private static string Serialize(ApiTokenDocument document)
    {
        var model = new TomlTable();
        var array = new TomlTableArray();
        foreach (var t in document.Tokens)
        {
            var table = new TomlTable
            {
                ["id"] = t.Id,
                ["hash"] = t.HashHex,
                ["label"] = t.Label,
                ["createdAt"] = t.CreatedAt.ToString("O", CultureInfo.InvariantCulture),
            };
            if (t.LastUsedAt is { } lu)
            {
                table["lastUsedAt"] = lu.ToString("O", CultureInfo.InvariantCulture);
            }
            if (!t.Scopes.IsDefaultOrEmpty)
            {
                var scopesArr = new TomlArray();
                foreach (var s in t.Scopes)
                {
                    scopesArr.Add(s);
                }
                table["scopes"] = scopesArr;
            }
            if (t.ExpiresAt is { } exp)
            {
                table["expiresAt"] = exp.ToString("O", CultureInfo.InvariantCulture);
            }
            array.Add(table);
        }
        model["token"] = array;
        return TomlSerializer.Serialize(model, TomlModelContext.Default);
    }
}
