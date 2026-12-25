using System.Numerics;

namespace RacingGame.Session.Rollback;

/// <summary>
/// Contacts que la cible a appliqués sans attendre le résolveur (contrat-contacts.md, section 2) : paire (résolveur), pas <c>c'</c>, correction appliquée au
/// contact en attente. Anneau préalloué de 32. Le définitif de la même paire à moins de <c>W</c> pas en retire ce qu'il remplace (<see cref="Consume"/>), le reste sort
/// quand le résolveur se tait (<see cref="Replace"/>) ; un provisoire que personne ne confirme reste appliqué et sort au bout de son horizon.
/// </summary>
internal sealed class ProvisionalContacts
{
    public const int Capacity = 32;

    // Provisionals of one pair at consecutive steps (a contact lasts many) share an entry, dated at their mean step weighted by ΔV: the ring holds a whole contact.
    private struct Entry
    {
        public byte Resolver;
        public long FirstStep, LastStep;
        public double Weight, WeightedStep;
        public Vector3 LinearDeltaV, AngularDeltaW, Shift;
        public readonly long Step => Weight > 0 ? (long)Math.Round(WeightedStep / Weight) : FirstStep;
    }

    /// <summary>Provisionals of the same pair at most this many steps apart share an entry, within <see cref="MergeSpanSteps"/> steps in all.</summary>
    public const int MergeGapSteps = 6, MergeSpanSteps = 24;

    private readonly Entry[] _entries = new Entry[Capacity];
    private int _count;

    public int Count => _count;
    /// <summary>Provisoires enregistrés, remplacés par un définitif, jamais confirmés (sortis de leur horizon), écrasés faute de place.</summary>
    public long Recorded { get; private set; }
    public long Replaced { get; private set; }
    public long Unconfirmed { get; private set; }
    public long Overflow { get; private set; }

    public void Reset()
    {
        _count = 0;
        Recorded = Replaced = Unconfirmed = Overflow = 0;
    }

    public void Add(byte resolver, long step, in Vector3 linearDeltaV, in Vector3 angularDeltaW, in Vector3 shift)
    {
        double weight = linearDeltaV.Length();
        Recorded++;
        if (_count > 0)
        {
            ref Entry last = ref _entries[_count - 1];
            if (last.Resolver == resolver && step - last.LastStep <= MergeGapSteps && step - last.FirstStep < MergeSpanSteps)
            {
                last.LastStep = step;
                last.Weight += weight;
                last.WeightedStep += weight * step;
                last.LinearDeltaV += linearDeltaV;
                last.AngularDeltaW += angularDeltaW;
                last.Shift += shift;
                return;
            }
        }
        if (_count == Capacity)
        {
            Array.Copy(_entries, 1, _entries, 0, Capacity - 1);
            _count--;
            Overflow++;
        }
        _entries[_count++] = new Entry { Resolver = resolver, FirstStep = step, LastStep = step, Weight = weight, WeightedStep = weight * step, LinearDeltaV = linearDeltaV, AngularDeltaW = angularDeltaW, Shift = shift };
    }

    /// <summary>
    /// Sort de l'anneau les provisoires de <paramref name="resolver"/> dont le pas est à au plus <paramref name="window"/> de l'intervalle
    /// [<paramref name="firstStep"/>, <paramref name="lastStep"/>] des définitifs et les rend en corrections de signe opposé, chacune datée à son pas (le pas moyen
    /// pondéré par ΔV pour des provisoires voisins, qui partagent une correction : le premier moment est conservé). Au plus <paramref name="removals"/>.Length corrections :
    /// les dernières absorbent le reste. Rend le nombre de provisoires retirés et, dans <paramref name="count"/>, celui des corrections écrites.
    /// </summary>
    public int Replace(byte resolver, long firstStep, long lastStep, int window, Span<ContactCorrection> removals, out int count)
    {
        double budget = double.PositiveInfinity;
        return Consume(resolver, firstStep, lastStep, window, ref budget, removals, out count);
    }

    /// <summary>
    /// Comme <see cref="Replace"/>, mais ne retire que <paramref name="budget"/> (somme des normes de ΔV des définitifs reçus), des plus anciens aux plus récents ; un
    /// provisoire entamé garde le reste. Les deux voitures ne découpent pas un contact aux mêmes pas : retirer tout un provisoire au premier définitif, qui n'en porte
    /// qu'une partie, ferait perdre à la cible le reste du choc jusqu'aux définitifs suivants. Rend le nombre de provisoires épuisés ; <paramref name="budget"/> rend le solde.
    /// </summary>
    public int Consume(byte resolver, long firstStep, long lastStep, int window, ref double budget, Span<ContactCorrection> removals, out int count)
    {
        int emptied = 0, taken = 0, kept = 0;
        count = 0;
        double weight = 0, weightedStep = 0;
        long earliest = 0, previous = 0;
        Vector3 linear = default, angular = default, shift = default;
        for (int i = 0; i < _count; i++)
        {
            Entry e = _entries[i];
            if (e.Resolver == resolver && e.Step >= firstStep - window && e.Step <= lastStep + window && (budget > 0 || e.Weight <= 0))
            {
                bool open = taken > 0;
                if (open && count < removals.Length - 1 && (e.FirstStep - previous > MergeGapSteps || e.Step - earliest >= MergeSpanSteps))
                {
                    removals[count++] = Close(earliest, weight, weightedStep, in linear, in angular, in shift);
                    open = false;
                }
                if (!open) { weight = weightedStep = 0; linear = angular = shift = default; earliest = e.FirstStep; }
                bool whole = e.Weight <= budget;
                double part = whole ? 1d : budget / e.Weight;
                float share = (float)part;
                Vector3 removedLinear = e.LinearDeltaV * share, removedAngular = e.AngularDeltaW * share, removedShift = e.Shift * share;
                double w = removedLinear.Length();
                weight += w;
                weightedStep += w * e.Step;
                previous = e.LastStep;
                linear -= removedLinear;
                angular -= removedAngular;
                shift -= removedShift;
                taken++;
                budget = whole ? budget - e.Weight : 0;
                if (whole) { emptied++; continue; }
                e.LinearDeltaV -= removedLinear;
                e.AngularDeltaW -= removedAngular;
                e.Shift -= removedShift;
                e.Weight *= 1 - part;
                e.WeightedStep *= 1 - part;
            }
            _entries[kept++] = e;
        }
        _count = kept;
        Replaced += emptied;
        if (taken > 0) removals[count++] = Close(earliest, weight, weightedStep, in linear, in angular, in shift);
        return emptied;
    }

    private static ContactCorrection Close(long earliest, double weight, double weightedStep, in Vector3 linear, in Vector3 angular, in Vector3 shift) =>
        new(weight > 0 ? (long)Math.Round(weightedStep / weight) : earliest, linear, angular, shift);

    /// <summary>Sort les provisoires dont le pas précède <paramref name="now"/> de plus de <paramref name="horizon"/> : ils restent appliqués et sont comptés.</summary>
    public void Expire(long now, long horizon)
    {
        int kept = 0;
        for (int i = 0; i < _count; i++)
        {
            if (_entries[i].LastStep + horizon < now) Unconfirmed++;
            else _entries[kept++] = _entries[i];
        }
        _count = kept;
    }
}
