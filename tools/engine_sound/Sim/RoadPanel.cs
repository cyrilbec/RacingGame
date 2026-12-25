namespace EngineSound.Sim;

/// <summary>Route, glisse et chocs à essayer.</summary>
public sealed partial class SimulatorForm
{
    private bool RoadKey(Keys key, bool down, bool press)
    {
        RoadEffects road = _sim.Road;
        switch (key)
        {
            case Keys.V: road.KerbHeld = down; return true;
            case Keys.X: road.SkidHeld = down; return true;
            case Keys.F: road.LockHeld = down; return true;
            case Keys.U: road.ScrapeHeld = down; return true;
            case Keys.N: if (press) road.Enabled = !road.Enabled; return true;
            case >= Keys.D1 and <= Keys.D7: if (press) road.Strike(key - Keys.D1); return true;
            case >= Keys.NumPad1 and <= Keys.NumPad7: if (press) road.Strike(key - Keys.NumPad1); return true;
            default: return false;
        }
    }
}
