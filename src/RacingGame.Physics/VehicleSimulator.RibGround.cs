using System.Numerics;
using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics;

/// <summary>
/// Hauteur de sol par bande (clé <c>contactPatch.groundHeightPerRib</c>, troisième vague, chantier « vibreurs ») : près d'un vibreur ou d'une marche latérale,
/// le sol est lu au centre de chaque bande (maillage de contact en <c>2b + 1</c> points sur la largeur du pneu, dents de vibreur avec la demi-largeur de la
/// bande) ; la charge verticale est celle de <see cref="RibGroundLaw"/>, la brosse reçoit la part et les surfaces de chaque bande, et le décalage du centre
/// de poussée devient un moment de renversement de la roue (<see cref="WheelContact.CenterShift"/>). Le relief fin de chaussée et les joints de dalles restent lus
/// une seule fois au centre. Hors zone, ou clé absente, rien de ce fichier ne s'exécute : le résultat est celui d'avant, au bit près.
/// </summary>
public sealed partial class VehicleSimulator
{
    private const int RibMax = PhysicsModelContactPatchSpecs.MaxRibs;

    /// <summary>Marge (m) autour du pneu où un vibreur déclenche déjà le travail par bande (la montée des hauteurs est continue : une bande hors du vibreur reste à zéro).</summary>
    private const float RibKerbMarginMeters = .04f;

    /// <summary>
    /// Tampons du pas, par roue puis par bande : intégralement réécrits (<c>Count</c> remis à zéro, puis rempli par l'échantillonnage) à chaque
    /// <see cref="SampleWheel"/>, avant toute lecture du même pas ; aucun état d'un pas à l'autre, donc ni Reset ni instantané
    /// (exclusion <c>VehicleSimulator._ribGround</c> de <c>SnapshotScenarios</c>).
    /// </summary>
    private sealed class RibGround
    {
        /// <summary>Nombre de bandes échantillonnées de la roue (0 : sol plan ou clé absente, ancien calcul).</summary>
        public readonly int[] Count = new int[4];
        public readonly bool[] Valid = new bool[4 * RibMax];
        /// <summary>Hauteur de sol de la bande relative au centre (m, verticale).</summary>
        public readonly float[] Height = new float[4 * RibMax];
        /// <summary>Part de l'appui de la bande (somme 1 si la roue touche).</summary>
        public readonly float[] Share = new float[4 * RibMax];
        /// <summary>Poids de chaque surface sous la bande (<see cref="SurfaceCount"/> par bande, somme 1).</summary>
        public readonly float[] Weights = new float[4 * RibMax * SurfaceCount];
        public readonly TireSurface[] Tables = new TireSurface[4 * RibMax * SurfaceCount];
        /// <summary>Décalage latéral du centre de poussée (m, + à gauche) et part de bandes qui touchent.</summary>
        public readonly float[] Shift = new float[4], Touch = new float[4];
    }

    private readonly RibGround _ribGround = new();

    /// <summary>Nombre de bandes dont la hauteur de sol est lue pour cette roue : 0 sans la clé, pour un adversaire (une seule ligne) ou avec moins de trois bandes.</summary>
    private int RibBandCount(int wheel)
    {
        if (_specs.PhysicsModel is not { } model) return 0;
        PhysicsModelAxleSpecs axle = wheel < 2 ? model.Front : model.Rear;
        if (axle.ContactPatch is not { GroundHeightPerRib: true } patch || !_discreteBrush.UsesBands(axle)) return 0;
        int bands = Math.Min(patch.Ribs, _modelState.BrushRibs);
        return bands >= 3 ? bands : 0;
    }

    private void ResetRibGround(int wheel)
    {
        _ribGround.Count[wheel] = 0;
        _ribGround.Shift[wheel] = 0f;
        _ribGround.Touch[wheel] = 1f;
    }

    /// <summary>
    /// Échantillonne le sol de chaque bande si la zone le justifie : un vibreur dans l'empreinte élargie, ou un écart latéral du sol aux bords du contact
    /// (au-delà du plan tangent) ; sinon faux, et le calcul à un seul centre s'applique tel quel. <paramref name="samples"/> et <paramref name="heights"/> :
    /// les cinq points du contact (centre, avant, arrière, gauche, droite), dont le centre doit exister.
    /// </summary>
    private bool SampleRibGround(int wheel, Vector3 center, Vector3 heading, ReadOnlySpan<TrackSurfaceSample> samples, ReadOnlySpan<float> heights,
        RoadProjection road, float waterDepth)
    {
        int bands = RibBandCount(wheel);
        float width = _specs.GetTireModel(wheel < 2).WidthMeters;
        if (bands == 0 || !float.IsFinite(heights[0]) || !(width > .05f)) return false;

        Vector3 lateral = Vector3.Cross(Vector3.UnitZ, heading);
        Vector3 n = samples[0].Normal;
        float slope = 0f;   // montée du plan tangent par mètre vers la gauche : le plan est retiré, la pente passe par la normale et le carrossage
        if (n.LengthSquared() > 1e-12f)
        {
            n = Vector3.Normalize(n);
            if (n.Z > .5f) slope = -(n.X * lateral.X + n.Y * lateral.Y) / n.Z;
        }
        float centerHeight = samples[0].HeightMeters, halfPatch = _specs.ContactPatchHalfWidthMeters, halfLength = _specs.ContactPatchHalfLengthMeters;
        Vector2 heading2 = new(heading.X, heading.Y);

        bool kerbNear = _kerbTeeth is not null &&
            _kerbTeeth.TrySample(new(center.X, center.Y), heading2, halfLength, .5f * width + RibKerbMarginMeters, out _);
        float deviation = 0f;
        if (float.IsFinite(heights[3])) deviation = MathF.Max(deviation, MathF.Abs(samples[3].HeightMeters - centerHeight - slope * halfPatch));
        if (float.IsFinite(heights[4])) deviation = MathF.Max(deviation, MathF.Abs(samples[4].HeightMeters - centerHeight + slope * halfPatch));
        float ramp = kerbNear ? 1f : RibGroundLaw.ZoneRamp(deviation);
        if (!(ramp > 0f)) return false;

        // Maillage de contact en 2b + 1 points, du bord gauche au bord droit ; le milieu de la bande centrale est le centre déjà lu.
        int o = wheel * RibMax, points = 2 * bands + 1;
        float bandWidth = width / bands;
        Array.Clear(_ribGround.Tables, o * SurfaceCount, bands * SurfaceCount);
        Span<float> pointHeights = stackalloc float[2 * RibMax + 1];
        Span<bool> pointValid = stackalloc bool[2 * RibMax + 1];
        for (int j = 0; j < points; j++)
        {
            float y = .5f * width - j * .5f * bandWidth;
            TrackSurfaceSample sample;
            bool ok;
            if (j == bands) { sample = samples[0]; ok = true; }
            else { Vector3 point = center + lateral * y; ok = _track!.TryQuery(in point, out sample); }
            pointValid[j] = ok;
            pointHeights[j] = 0f;
            if (!ok) continue;
            pointHeights[j] = sample.HeightMeters - centerHeight - slope * y;
            if (_water is not null) sample.WaterDepthMeters = waterDepth;
            ApplyRubber(ref sample, road);
            RibGroundLaw.PointBands(j, bands, out int first, out int second);
            float weight = RibGroundLaw.PointWeight(j);
            if (first >= 0) AddSurfaceSample(_ribGround.Tables.AsSpan((o + first) * SurfaceCount, SurfaceCount), in sample, weight);
            if (second >= 0) AddSurfaceSample(_ribGround.Tables.AsSpan((o + second) * SurfaceCount, SurfaceCount), in sample, weight);
        }
        Span<float> bandHeights = stackalloc float[RibMax];
        Span<bool> bandValid = stackalloc bool[RibMax];
        RibGroundLaw.BandHeights(pointHeights, pointValid, bands, bandHeights, bandValid);

        for (int b = 0; b < bands; b++)
        {
            Span<TireSurface> table = _ribGround.Tables.AsSpan((o + b) * SurfaceCount, SurfaceCount);
            float total = 0f;
            foreach (ref readonly TireSurface entry in table) total += entry.Weight;
            bool valid = bandValid[b] && total > 0f;
            _ribGround.Valid[o + b] = valid;
            // Hauteur : maillage (montée progressive hors vibreur) + dents de vibreur de la bande, filtrées par sa propre empreinte.
            float height = bandHeights[b] * ramp;
            if (valid && _kerbTeeth is not null)
            {
                Vector3 middle = center + lateral * RibGroundLaw.BandCenter(b, bands, bandWidth);
                if (_kerbTeeth.TrySample(new(middle.X, middle.Y), heading2, halfLength, .5f * bandWidth, out KerbTeethSample teeth))
                    height += teeth.HeightMeters;
            }
            _ribGround.Height[o + b] = valid ? height : 0f;
            if (valid) NormalizePatch(table, total);
            for (int i = 0; i < SurfaceCount; i++) _ribGround.Weights[(o + b) * SurfaceCount + i] = valid ? table[i].Weight : 0f;
        }
        _ribGround.Count[wheel] = bands;
        return true;
    }

    /// <summary>
    /// Écrasement équivalent de la roue, parts de bandes et décalage du centre de poussée à partir de l'écrasement brut au centre (négatif possible),
    /// puis surfaces de l'empreinte entière reconstruites comme la moyenne des surfaces des bandes pondérée par leur part (aucune surface comptée deux fois).
    /// </summary>
    private float ApplyRibLoads(int wheel, float rawDeflection, float normalZ, Span<TireSurface> patch)
    {
        int bands = _ribGround.Count[wheel], o = wheel * RibMax;
        float bandWidth = _specs.GetTireModel(wheel < 2).WidthMeters / bands;
        float deflection = RibGroundLaw.Distribute(rawDeflection, _ribGround.Height.AsSpan(o, bands), _ribGround.Valid.AsSpan(o, bands), bands,
            bandWidth, normalZ, _ribGround.Share.AsSpan(o, bands), out float shift, out float touching);
        _ribGround.Shift[wheel] = shift;
        _ribGround.Touch[wheel] = touching;

        // Sans appui (aucune bande ne touche), l'empreinte reste décrite à parts égales pour la télémétrie de surface.
        Span<float> weight = stackalloc float[RibMax];
        float total = 0f;
        for (int b = 0; b < bands; b++)
        {
            weight[b] = deflection > 0f ? _ribGround.Share[o + b] : _ribGround.Valid[o + b] ? 1f : 0f;
            total += weight[b];
        }
        if (!(total > 0f)) return deflection;
        for (int b = 0; b < bands; b++)
        {
            float share = weight[b] / total;
            if (!(share > 0f)) continue;
            ReadOnlySpan<TireSurface> table = _ribGround.Tables.AsSpan((o + b) * SurfaceCount, SurfaceCount);
            for (int i = 0; i < SurfaceCount; i++)
            {
                if (!(table[i].Weight > 0f)) continue;
                float w = share * table[i].Weight;
                ref TireSurface entry = ref patch[i];
                entry.Weight += w;
                entry.Grip += w * table[i].Grip;
                entry.Roughness += w * table[i].Roughness;
                entry.WaterDepth += w * table[i].WaterDepth;
            }
        }
        foreach (ref TireSurface entry in patch)
        {
            if (!(entry.Weight > 0f)) continue;
            entry.Grip /= entry.Weight;
            entry.Roughness /= entry.Weight;
            entry.WaterDepth /= entry.Weight;
        }
        return deflection;
    }
}
