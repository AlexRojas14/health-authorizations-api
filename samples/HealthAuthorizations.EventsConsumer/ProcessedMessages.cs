namespace HealthAuthorizations.EventsConsumer;

/// <summary>
/// Remembers recently processed message ids. The publisher delivers at least once, so the
/// same event can arrive twice; a real consumer stores the ids in its own database, in the
/// same transaction as its side effects. This bounded in-memory version keeps the sample simple.
/// </summary>
internal sealed class ProcessedMessages
{
    private const int Capacity = 10_000;
    private readonly HashSet<string> _ids = [];
    private readonly Queue<string> _order = new();
    private readonly Lock _lock = new();

    /// <summary>Returns false when the id was already processed.</summary>
    public bool TryAdd(string messageId)
    {
        lock (_lock)
        {
            if (!_ids.Add(messageId))
            {
                return false;
            }

            _order.Enqueue(messageId);
            if (_order.Count > Capacity)
            {
                _ids.Remove(_order.Dequeue());
            }

            return true;
        }
    }
}
