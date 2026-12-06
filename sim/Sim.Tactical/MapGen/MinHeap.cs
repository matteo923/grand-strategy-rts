namespace Sim.Tactical.MapGen
{
    /// <summary>
    /// Tas binaire minimal de clés <see cref="long"/> (T-S2-03), qui double sa capacité quand il est plein.
    /// Les appelants rangent l'indice de cellule dans les bits bas de la clé : l'ordre est total, donc déterministe.
    /// </summary>
    internal sealed class MinHeap
    {
        private long[] _keys;

        internal MinHeap(int capacity) => _keys = new long[capacity];

        internal int Count { get; private set; }

        internal void Clear() => Count = 0;

        internal void Push(long key)
        {
            if (Count == _keys.Length)
            {
                System.Array.Resize(ref _keys, _keys.Length * 2);
            }
            int i = Count++;
            while (i > 0)
            {
                int parent = (i - 1) >> 1;
                if (_keys[parent] <= key)
                {
                    break;
                }
                _keys[i] = _keys[parent];
                i = parent;
            }
            _keys[i] = key;
        }

        internal long Pop()
        {
            long top = _keys[0];
            long last = _keys[--Count];
            int i = 0;
            while (true)
            {
                int child = 2 * i + 1;
                if (child >= Count)
                {
                    break;
                }
                if (child + 1 < Count && _keys[child + 1] < _keys[child])
                {
                    child++;
                }
                if (_keys[child] >= last)
                {
                    break;
                }
                _keys[i] = _keys[child];
                i = child;
            }
            if (Count > 0)
            {
                _keys[i] = last;
            }
            return top;
        }
    }
}
