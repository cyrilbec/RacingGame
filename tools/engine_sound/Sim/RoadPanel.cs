namespace EngineSound.Sim;

/// <summary>Route, glisse et chocs à essayer.</summary>
public sealed partial class SimulatorForm
{
    private bool RoadKey(Keys key, bool down, bool press)
    {
        RoadEffects road = _sim.Road;
        if (_sim.Contacts.Computed && TrialOf(key) is { } trial)
        {
            if (press) _sim.Try(trial);
            else if (!down && key is < Keys.D0 or > Keys.D9 and < Keys.NumPad0 or > Keys.NumPad9) _sim.EndTrial();
            return true;
        }
        switch (key)
        {
            case Keys.V: road.KerbHeld = down; return true;
            case Keys.X: road.SkidHeld = down; return true;
            case Keys.F: road.LockHeld = down; return true;
            case Keys.U: road.ScrapeHeld = down; return true;
            case Keys.H: if (press) { _sim.EndTrial(); _sim.Contacts.Computed = !_sim.Contacts.Computed; } return true;
            case Keys.N: if (press) road.Enabled = !road.Enabled; return true;
            case >= Keys.D1 and <= Keys.D7: if (press) road.Strike(key - Keys.D1); return true;
            case >= Keys.NumPad1 and <= Keys.NumPad7: if (press) road.Strike(key - Keys.NumPad1); return true;
            default: return false;
        }
    }

    /// <summary>Essai de contact d'une touche : chiffres (0 : le dixième), et les quatre touches maintenues.</summary>
    private static int? TrialOf(Keys key) => key switch
    {
        >= Keys.D0 and <= Keys.D9 => (key - Keys.D0 + 9) % 10,
        >= Keys.NumPad0 and <= Keys.NumPad9 => (key - Keys.NumPad0 + 9) % 10,
        Keys.V => ContactBench.Kerb, Keys.X => ContactBench.Drift, Keys.F => ContactBench.Locked, Keys.U => ContactBench.Barrier,
        _ => null
    };
}
