using RacingGame.Physics.Contracts;

namespace RacingGame.Session.Rollback;

/// <summary>
/// Corrections d'un même travail (contrat-rollback.md, section 4), préallouée à <see cref="RollbackBudget.MaxCorrectionsPerWork"/> entrées.
/// Le thread de simulation ajoute ; le thread de la copie fantôme (ou la simulation, en immédiat) lit : <see cref="Count"/> publie l'entrée écrite avant lui.
/// Une correction n'est appliquée qu'une fois : le contact en attente de l'historique la porte ensuite (<c>baked</c>), même si le travail repart plus tôt.
/// </summary>
internal sealed class CorrectionList
{
    private readonly ContactCorrection[] _items = new ContactCorrection[RollbackBudget.MaxCorrectionsPerWork];
    private readonly bool[] _baked = new bool[RollbackBudget.MaxCorrectionsPerWork];
    private int _count;

    public int Count => Volatile.Read(ref _count);
    public bool IsFull => _count >= _items.Length;
    public ContactCorrection this[int index] => _items[index];

    /// <summary>Vide la liste : la copie fantôme ne doit pas la lire.</summary>
    public void Clear()
    {
        Array.Clear(_baked);
        Interlocked.Exchange(ref _count, 0);
    }

    /// <summary>Ajoute une correction (barrière complète : le lecteur la voit s'il lit <see cref="Count"/> après avoir publié son pas).</summary>
    public bool TryAdd(in ContactCorrection correction)
    {
        if (_count >= _items.Length) return false;
        _items[_count] = correction;
        Interlocked.Exchange(ref _count, _count + 1);
        return true;
    }

    /// <summary>Le contact en attente du pas <paramref name="step"/> plus les corrections qui le visent et qu'il ne porte pas encore.</summary>
    public PendingContactState Apply(long step, PendingContactState pending)
    {
        int count = Count;
        for (int i = 0; i < count; i++)
        {
            ref ContactCorrection c = ref _items[i];
            if (c.FirstStep != step || _baked[i]) continue;
            _baked[i] = true;
            pending = new PendingContactState(pending.LinearVelocity + c.LinearDeltaV, pending.AngularVelocity + c.AngularDeltaW,
                pending.PositionShift + c.PositionShift, true);
        }
        return pending;
    }
}
