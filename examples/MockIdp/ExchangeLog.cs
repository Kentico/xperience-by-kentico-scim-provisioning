#nullable enable

namespace MockIdp;

/// <summary>In-memory log of SCIM exchanges (newest kept, capped). Cleared on restart.</summary>
public sealed class ExchangeLog
{
    private const int Capacity = 1000;

    private readonly LinkedList<ScimExchange> entries = new();
    private readonly Lock sync = new();
    private long nextId;

    public void Add(ScimExchange exchange)
    {
        lock (sync)
        {
            exchange.Id = ++nextId;
            entries.AddLast(exchange);
            if (entries.Count > Capacity)
            {
                entries.RemoveFirst();
            }
        }
    }

    /// <summary>The newest <paramref name="take"/> entries, newest first.</summary>
    public IReadOnlyList<ScimExchange> Recent(int take)
    {
        lock (sync)
        {
            return entries.Reverse().Take(Math.Clamp(take, 0, Capacity)).ToList();
        }
    }

    public void Clear()
    {
        lock (sync)
        {
            entries.Clear();
        }
    }
}
