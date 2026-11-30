using System.Collections.Concurrent;
using Knock.Market.Api.Modules.Media.Domain;

namespace Knock.Market.Api.Modules.Media.Data;

/// <summary>
/// In-memory <see cref="IMediaFileStore"/> for unit tests. Never registered in production.
/// </summary>
internal sealed class InMemoryMediaFileStore : IMediaFileStore
{
    private readonly ConcurrentDictionary<Guid, StoredMediaFile> _files = new();
    private readonly Lock _limitGate = new();

    public Task AddAsync(MediaFile file, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (!_files.TryAdd(file.Id, new StoredMediaFile(file, "1")))
        {
            throw new InvalidOperationException("A media file with the same id already exists.");
        }

        return Task.CompletedTask;
    }

    public Task<PendingAddResult> AddPendingWithinLimitAsync(MediaFile file, int limit, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);
        lock (_limitGate)
        {
            var valid = _files.Values
                .Select(stored => stored.File)
                .Where(other => other.State == MediaFileState.Pending && other.ConfirmBefore > now && string.Equals(other.OwnerId, file.OwnerId, StringComparison.Ordinal))
                .ToList();
            if (valid.Count >= limit)
            {
                return Task.FromResult(new PendingAddResult(false, valid.Min(other => other.ConfirmBefore)));
            }

            if (!_files.TryAdd(file.Id, new StoredMediaFile(file, "1")))
            {
                throw new InvalidOperationException("A media file with the same id already exists.");
            }

            return Task.FromResult(new PendingAddResult(true, null));
        }
    }

    public Task<StoredMediaFile?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(_files.TryGetValue(id, out var stored) ? stored : null);

    public Task<IReadOnlyList<MediaFile>> ListByOwnerAsync(string ownerId, int limit, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<MediaFile>>(
            [.. _files.Values.Select(stored => stored.File).Where(file => string.Equals(file.OwnerId, ownerId, StringComparison.Ordinal)).Take(limit)]);

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        _files.TryRemove(id, out _);
        return Task.CompletedTask;
    }

    public Task<bool> TryReplaceAsync(MediaFile file, string expectedVersion, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);
        var stored = new StoredMediaFile(file, (int.Parse(expectedVersion, System.Globalization.CultureInfo.InvariantCulture) + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
        return Task.FromResult(_files.TryGetValue(file.Id, out var current)
            && current.Version == expectedVersion
            && _files.TryUpdate(file.Id, stored, current));
    }
}
