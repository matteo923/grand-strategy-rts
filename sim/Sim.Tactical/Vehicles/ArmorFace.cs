using Core.Math;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Face de blindage (T-S5-01) : épaisseur <c>t</c> en mm (0 : ouverte ou non blindée), inclinaison par rapport à la
    /// position de référence de la face (verticale pour l'avant, les flancs et l'arrière ; horizontale pour le toit et le
    /// plancher) en degrés, dans [0, 90[, et acier. La normale qui en découle est l'affaire de la géométrie (T-S5-02).
    /// </summary>
    public readonly struct ArmorFace
    {
        public ArmorFace(Fix thicknessMm, Fix slopeDeg, ArmorMaterial material)
        {
            ThicknessMm = thicknessMm;
            SlopeDeg = slopeDeg;
            Material = material;
        }

        public Fix ThicknessMm { get; }

        public Fix SlopeDeg { get; }

        public ArmorMaterial Material { get; }
    }
}
