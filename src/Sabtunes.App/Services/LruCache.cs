using System.Diagnostics.CodeAnalysis;

namespace Sabtunes.App.Services;

/// <summary>
/// A fixed-size cache that evicts the least recently used entry. Not thread-safe.
/// </summary>
/// <typeparam name="TKey">The key type.</typeparam>
/// <typeparam name="TValue">The value type.</typeparam>
internal sealed class LruCache<TKey, TValue>
    where TKey : notnull
{
    private readonly int _capacity;
    private readonly Dictionary<TKey, LinkedListNode<KeyValuePair<TKey, TValue>>> _nodes;
    private readonly LinkedList<KeyValuePair<TKey, TValue>> _usageOrder = new();

    public LruCache(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

        _capacity = capacity;
        _nodes = new Dictionary<TKey, LinkedListNode<KeyValuePair<TKey, TValue>>>(capacity);
    }

    public int Count => _nodes.Count;

    public bool TryGet(TKey key, [MaybeNullWhen(false)] out TValue value)
    {
        if (!_nodes.TryGetValue(key, out var node))
        {
            value = default;
            return false;
        }

        MarkUsed(node);
        value = node.Value.Value;
        return true;
    }

    public void Add(TKey key, TValue value)
    {
        if (_nodes.Remove(key, out var existing))
        {
            _usageOrder.Remove(existing);
        }

        _nodes[key] = _usageOrder.AddFirst(new KeyValuePair<TKey, TValue>(key, value));

        if (_nodes.Count > _capacity)
        {
            var leastRecent = _usageOrder.Last!;
            _usageOrder.RemoveLast();
            _nodes.Remove(leastRecent.Value.Key);
        }
    }

    public void Clear()
    {
        _nodes.Clear();
        _usageOrder.Clear();
    }

    private void MarkUsed(LinkedListNode<KeyValuePair<TKey, TValue>> node)
    {
        _usageOrder.Remove(node);
        _usageOrder.AddFirst(node);
    }
}
