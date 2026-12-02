using System;

namespace Core.Sim
{
    /// <summary>
    /// File des commandes à jouer, triée par (tick, joueur, séquence) quel que soit l'ordre d'arrivée.
    /// Tableau trié par insertion (recherche dichotomique) : la lecture d'un tick n'alloue rien.
    /// Refuse une clé en double (l'ordre doit être total) et une commande d'un tick déjà joué.
    /// </summary>
    public sealed class CommandQueue
    {
        private Command[] _items;
        private int _head;
        private int _count;
        private long _nextTick;

        public CommandQueue(int capacity = 64)
        {
            _items = new Command[capacity < 1 ? 1 : capacity];
        }

        /// <summary>Nombre de commandes en attente.</summary>
        public int Count => _count;

        /// <summary>Premier tick qui n'a pas encore été lu par <see cref="TakeTick"/>.</summary>
        public long NextTick => _nextTick;

        public void Enqueue(in Command command)
        {
            if (command.Tick < _nextTick)
            {
                throw new ArgumentOutOfRangeException(nameof(command), $"commande en retard : tick {command.Tick} déjà joué");
            }
            int lo = _head, hi = _head + _count;
            while (lo < hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                int cmp = Command.CompareKeys(_items[mid], command);
                if (cmp == 0)
                {
                    throw new ArgumentException($"clé en double : {command}", nameof(command));
                }
                if (cmp < 0)
                {
                    lo = mid + 1;
                }
                else
                {
                    hi = mid;
                }
            }
            if (_head + _count == _items.Length)
            {
                lo -= _head;
                MakeRoom();
                lo += _head;
            }
            int end = _head + _count;
            Array.Copy(_items, lo, _items, lo + 1, end - lo);
            _items[lo] = command;
            _count++;
        }

        /// <summary>
        /// Retire et rend les commandes du tick <paramref name="tick"/>, dans l'ordre. La vue rendue reste valide
        /// jusqu'au prochain <see cref="Enqueue"/>. Lève si des commandes d'un tick antérieur n'ont pas été lues.
        /// </summary>
        public ReadOnlySpan<Command> TakeTick(long tick)
        {
            if (tick < _nextTick)
            {
                throw new ArgumentOutOfRangeException(nameof(tick), $"tick {tick} déjà lu");
            }
            if (_count > 0 && _items[_head].Tick < tick)
            {
                throw new InvalidOperationException($"commande du tick {_items[_head].Tick} jamais jouée");
            }
            int n = 0;
            while (n < _count && _items[_head + n].Tick == tick)
            {
                n++;
            }
            var due = new ReadOnlySpan<Command>(_items, _head, n);
            _head += n;
            _count -= n;
            _nextTick = tick + 1;
            return due;
        }

        // Ramène les commandes en début de tableau, ou double la capacité si le tableau est plein.
        private void MakeRoom()
        {
            if (_count < _items.Length / 2)
            {
                Array.Copy(_items, _head, _items, 0, _count);
            }
            else
            {
                var grown = new Command[_items.Length * 2];
                Array.Copy(_items, _head, grown, 0, _count);
                _items = grown;
            }
            _head = 0;
        }
    }
}
