namespace EngineSound.Sim;

/// <summary>Route, glisse et chocs à essayer.</summary>
public sealed partial class SimulatorForm
{
    private void RoadPanel()
    {
        TunablePanel t = _tunables;
        RoadEffects road = _sim.Road;
        string[] grounds = ["route", "vibreur", "herbe", "gravier", "sable"];
        t.Title("Route, pneus et freins à l'essai");
        t.Choice("Sous les roues gauches", grounds, (int)road.Left, v => road.Left = (Ground)v);
        t.Choice("Sous les roues droites", grounds, (int)road.Right, v => road.Right = (Ground)v);
        t.Slider("Vitesse d'essai (km/h, 0 : celle de la voiture)", 0, 300, () => road.TestKmh, v => road.TestKmh = v);
        t.Slider("Glisse des pneus (m/s)", 0, 20, () => road.Slide, v => road.Slide = v);
        t.Slider("Méplat des pneus (mm)", 0, 5, () => road.FlatSpotMm, v => road.FlatSpotMm = v);
        t.Slider("Pas des dents du vibreur (m)", .1, 1, () => road.KerbPitch, v => road.KerbPitch = v);
        t.Slider("Hauteur des dents (mm)", 2, 25, () => road.KerbHeightMm, v => road.KerbHeightMm = v);
        t.Slider("Frottement des freins", 0, 1, () => road.BrakeRub, v => road.BrakeRub = v);
        t.Slider("Bosses de la route", 0, 1, () => road.Bumps, v => road.Bumps = v);
        t.Slider("Route mouillée", 0, 1, () => road.Wet, v => road.Wet = v);
        t.Slider("Pluie", 0, 1, () => road.Rain, v => road.Rain = v);
        t.Title("Chocs à l'essai");
        t.Slider("Force", .05, 1, () => road.Strength, v => road.Strength = v);
        t.Buttons([.. RoadEffects.Impacts.Select((x, i) => ($"{i + 1} {x.Name}", (Action)(() => road.Strike(i))))]);
        t.Slider("Volume des chocs, de la pluie et du raclement", 0, 2, () => road.Volume, v => road.Volume = v);
    }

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
