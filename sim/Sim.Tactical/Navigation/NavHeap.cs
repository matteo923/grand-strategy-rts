namespace Sim.Tactical.Navigation
{
    /// <summary>
    /// Tas binaire de couples (clé, élément) rangés par clé puis par élément : ordre total, donc déterministe (T-S3-03).
    /// Double sa capacité quand il est plein (rare : capacité initiale = nombre de cellules ou de nœuds).
    /// </summary>
    internal sealed class NavHeap
    {
        private long[] _keys;
        private int[] _items;

        internal NavHeap(int capacity)
        {
            _keys = new long[capacity];
            _items = new int[capacity];
        }

        internal int Count { get; private set; }

        internal void Clear() => Count = 0;

        internal void Push(long key, int item)
        {
            if (Count == _keys.Length)
            {
                System.Array.Resize(ref _keys, _keys.Length * 2);
                System.Array.Resize(ref _items, _items.Length * 2);
            }
            int i = Count++;
            while (i > 0)
            {
                int parent = (i - 1) >> 1;
                if (!Less(key, item, _keys[parent], _items[parent]))
                {
                    break;
                }
                _keys[i] = _keys[parent];
                _items[i] = _items[parent];
                i = parent;
            }
            _keys[i] = key;
            _items[i] = item;
        }

        internal int Pop()
        {
            int top = _items[0];
            long lastKey = _keys[--Count];
            int lastItem = _items[Count];
            int i = 0;
            while (true)
            {
                int child = 2 * i + 1;
                if (child >= Count)
                {
                    break;
                }
                if (child + 1 < Count && Less(_keys[child + 1], _items[child + 1], _keys[child], _items[child]))
                {
                    child++;
                }
                if (!Less(_keys[child], _items[child], lastKey, lastItem))
                {
                    break;
                }
                _keys[i] = _keys[child];
                _items[i] = _items[child];
                i = child;
            }
            if (Count > 0)
            {
                _keys[i] = lastKey;
                _items[i] = lastItem;
            }
            return top;
        }

        private static bool Less(long ka, int ia, long kb, int ib) => ka < kb || (ka == kb && ia < ib);
    }
}
