using System;
using Core.Data;
using Core.Math;
using Sim.Tactical.Map;
using Sim.Tactical.MapGen;
using Sim.Tactical.Props;

namespace Sim.Tactical.Debug
{
    /// <summary>
    /// Scène des calques de debug (T-S2-07) tirée d'une <see cref="GeneratedMap"/> : copie de la carte où l'emprise de
    /// chaque maison bloque passage et vue, un décor <see cref="DebugOverlayStyle.TreePropId"/> au centre de la cellule
    /// de chaque arbre, et les <see cref="DerivedLayers"/> qui en découlent. La carte générée n'est pas modifiée. Les
    /// maisons ne deviennent pas encore des bâtiments (<see cref="BuildingLayer"/>) : elles ne donnent pas de couverture.
    /// </summary>
    public sealed class OverlayScene
    {
        public OverlayScene(GeneratedMap generated, DataRegistry<PropDefinition> propTypes, DebugOverlayStyle style)
        {
            if (generated == null || propTypes == null || style == null)
            {
                throw new ArgumentNullException(generated == null ? nameof(generated) : propTypes == null ? nameof(propTypes) : nameof(style));
            }
            TacticalMap source = generated.Map;
            Map = new TacticalMap(source.Width, source.Height);
            source.Heights.CopyTo(Map.Heights);
            source.Grounds.CopyTo(Map.Grounds);
            source.Wetness.CopyTo(Map.Wetness);
            source.Blockers.CopyTo(Map.Blockers);
            ReadOnlySpan<int> houses = generated.Houses;
            for (int h = 0; h + 3 < houses.Length; h += 4)
            {
                int x1 = Math.Min(houses[h] + houses[h + 2], Map.Width), y1 = Math.Min(houses[h + 1] + houses[h + 3], Map.Height);
                for (int y = Math.Max(houses[h + 1], 0); y < y1; y++)
                {
                    for (int x = Math.Max(houses[h], 0); x < x1; x++)
                    {
                        Map.Blockers[y * Map.Width + x] |= BlockerFlags.Movement | BlockerFlags.Vision;
                    }
                }
            }
            int tree = propTypes.IndexOf(style.TreePropId);
            ReadOnlySpan<int> trees = generated.Trees;
            Props = new PropLayer(propTypes, trees.Length);
            Fix half = Fix.FromRatio(1, 2);
            for (int i = 0; i < trees.Length; i++)
            {
                int x = trees[i] % Map.Width, y = trees[i] / Map.Width;
                Props.Add(tree, new FVec2((Fix)x + half, (Fix)y + half), Fix.Zero);
            }
            Layers = new DerivedLayers(Map, Props, null);
        }

        public TacticalMap Map { get; }

        public PropLayer Props { get; }

        public DerivedLayers Layers { get; }
    }
}
