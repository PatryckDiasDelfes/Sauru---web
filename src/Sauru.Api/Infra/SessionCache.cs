using System.Collections.Concurrent;

namespace Sauru.Api.Infra;

public sealed record SessionEntry(long UserId, string Stamp, bool Active);

public class SessionCache(TimeSpan? ttl = null)
{
    private readonly TimeSpan _ttl = ttl ?? TimeSpan.FromSeconds(30);
    private readonly ConcurrentDictionary<long, (SessionEntry Entry, DateTime ExpiresAtUtc)> _entries = new();

    public bool TryGet(long userId, out SessionEntry? entry)
    {
        if (_entries.TryGetValue(userId, out var cached))
        {
            if (cached.ExpiresAtUtc > DateTime.UtcNow)
            {
                entry = cached.Entry;
                return true;
            }

            _entries.TryRemove(KeyValuePair.Create(userId, cached));
        }

        entry = null;
        return false;
    }

    public void Set(long userId, SessionEntry entry) =>
        _entries[userId] = (entry, DateTime.UtcNow.Add(_ttl));

    public void Invalidate(long userId) =>
        _entries.TryRemove(userId, out _);
}
