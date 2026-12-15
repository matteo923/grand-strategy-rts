#nullable enable
using System;
using Sim.Tactical.Combat;
using Sim.Tactical.Units;
using Sim.Tactical.Vision;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Fil d'événements de la bataille (T-S6-05), sans <c>UnityEngine</c> : compare l'état de la simulation à la lecture
    /// précédente, vu d'un camp. La première lecture fixe l'état de référence sans événement ; ensuite, chaque changement compte
    /// une fois : soldat tué ou blessé grave (camp du joueur), ennemi abattu, premier ennemi repéré (contact), escouade clouée,
    /// escouade en déroute. Ordre fixe dans une lecture : soldats par indice croissant, contact, escouades par indice croissant.
    /// Anneau des <c>capacity</c> plus récents ; la simulation n'est jamais écrite. Aucune allocation après la construction.
    /// </summary>
    public sealed class TacticalEventFeed
    {
        private const byte Fit = 0, Hurt = 1, Gone = 2;

        private readonly byte[] _state;
        private readonly bool[] _pinned;
        private readonly bool[] _broken;
        private readonly bool[] _own;
        private readonly TacticalEvent[] _ring;
        private int _known = -1;
        private bool _contact;
        private int _next;

        public TacticalEventFeed(int soldierCapacity, int squadCount, int capacity)
        {
            if (soldierCapacity <= 0 || squadCount <= 0 || capacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), "capacités positives attendues");
            }
            _state = new byte[soldierCapacity];
            _pinned = new bool[squadCount];
            _broken = new bool[squadCount];
            _own = new bool[squadCount];
            _ring = new TacticalEvent[capacity];
        }

        /// <summary>Nombre d'événements gardés (au plus la capacité).</summary>
        public int Count { get; private set; }

        /// <summary>Événement de rang <paramref name="index"/>, 0 = le plus récent.</summary>
        public TacticalEvent Get(int index)
        {
            if ((uint)index >= (uint)Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, $"{Count} événements");
            }
            return _ring[(_next - 1 - index + _ring.Length) % _ring.Length];
        }

        /// <summary>Clé de localisation du texte d'un genre d'événement (<c>data/loc/*/hud.json</c>).</summary>
        public static string KeyOf(TacticalEventKind kind) => kind switch
        {
            TacticalEventKind.Contact => "hud.event.contact",
            TacticalEventKind.EnemyKilled => "hud.event.enemy_killed",
            TacticalEventKind.SoldierKilled => "hud.event.soldier_killed",
            TacticalEventKind.SoldierWounded => "hud.event.soldier_wounded",
            TacticalEventKind.SquadPinned => "hud.event.squad_pinned",
            _ => "hud.event.squad_broken",
        };

        /// <summary>Lit la simulation vue du camp <paramref name="side"/> et ajoute les événements apparus depuis la lecture précédente.</summary>
        public void Observe(InfantrySimulation sim, int side)
        {
            Soldiers soldiers = sim.Soldiers;
            Visibility visibility = sim.Visibility ?? throw new InvalidOperationException("fil d'événements : visibilité requise");
            Morale? morale = sim.Fire?.Morale;
            int n = soldiers.Count;
            if (n > _state.Length)
            {
                throw new InvalidOperationException($"{n} soldats pour un fil de {_state.Length}");
            }
            long tick = sim.CurrentTick;
            bool contact = false;
            Array.Clear(_own, 0, _own.Length);
            for (int i = 0; i < n; i++)
            {
                SoldierState s = soldiers.StateOf(i);
                byte now = s == SoldierState.Dead ? Gone : s == SoldierState.Wounded ? Hurt : Fit;
                int squad = soldiers.SquadOf(i);
                bool own = visibility.SideOf(i) == side;
                _own[squad] |= own;
                contact |= !own && now != Gone && visibility.IsVisibleTo(side, i);
                if (_known >= 0 && i < _known && now > _state[i])
                {
                    if (now == Gone)
                    {
                        Push(own ? TacticalEventKind.SoldierKilled : TacticalEventKind.EnemyKilled, own ? squad : -1, tick);
                    }
                    else if (own)
                    {
                        Push(TacticalEventKind.SoldierWounded, squad, tick);
                    }
                }
                _state[i] = now;
            }
            if (_known >= 0 && contact && !_contact)
            {
                Push(TacticalEventKind.Contact, -1, tick);
            }
            _contact = contact;
            for (int q = 0; q < _own.Length && morale != null; q++)
            {
                bool pinned = _own[q] && morale.IsSquadPinned(q), broken = _own[q] && morale.MoraleLevelOf(q) >= MoraleLevel.Broken;
                if (_known >= 0 && pinned && !_pinned[q])
                {
                    Push(TacticalEventKind.SquadPinned, q, tick);
                }
                if (_known >= 0 && broken && !_broken[q])
                {
                    Push(TacticalEventKind.SquadBroken, q, tick);
                }
                _pinned[q] = pinned;
                _broken[q] = broken;
            }
            _known = n;
        }

        private void Push(TacticalEventKind kind, int squad, long tick)
        {
            _ring[_next] = new TacticalEvent(kind, squad, tick);
            _next = (_next + 1) % _ring.Length;
            Count = Math.Min(Count + 1, _ring.Length);
        }
    }
}
