// T-S3-06 : ce que l'interface de sélection lit de la bataille en cours et la seule chose qu'elle y écrit (des ordres).
// Implémenté par la scène qui fait tourner la simulation tactique (démo de T-S3-07) ; aucune règle de jeu ici.
#nullable enable
using Sim.Tactical.Map;
using Sim.Tactical.Navigation;
using Sim.Tactical.Props;
using Sim.Tactical.Units;

namespace Game.Presentation.Selection
{
    public interface ITacticalScene
    {
        TacticalMap Map { get; }

        Soldiers Soldiers { get; }

        Formations Formations { get; }

        Navigator Navigator { get; }

        NavGrid Grid { get; }

        /// <summary>Bâtiments de la carte, ou <c>null</c>.</summary>
        BuildingLayer? Buildings { get; }

        /// <summary>Envoie l'ordre : la scène l'horodate au prochain tick joué (il agit au tick suivant, T-S3-05).</summary>
        void Submit(in Order order);
    }
}
