namespace EngineSound.Sim;

/// <summary>Route, glisse et chocs à essayer.</summary>
public sealed partial class SimulatorForm
{
    private bool RoadKey(Keys key, bool down, bool press)
    {
        if (TrialOf(key) is { } trial)
        {
            if (press) _sim.Try(trial);
            else if (!down && key is < Keys.D0 or > Keys.D9 and < Keys.NumPad0 or > Keys.NumPad9) _sim.EndTrial();
            return true;
        }
        if (key != Keys.N) return false;
        if (press) _sim.Road.Enabled = !_sim.Road.Enabled;
        return true;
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
