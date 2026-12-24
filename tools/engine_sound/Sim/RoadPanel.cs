using RacingGame.Audio;

namespace EngineSound.Sim;

/// <summary>Route, glisse, chocs et bruits d'habitacle à essayer, pour toutes les voitures du simulateur.</summary>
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
        t.Slider("Volume des chocs, de la pluie et des bruits ajoutés", 0, 2, () => road.Volume, v => road.Volume = v);
        if (_pipe is null) return;
        // Les autres voitures ont ces niveaux dans leurs propres réglages.
        t.Title("Niveaux des pneus et de la caisse");
        foreach (CarSynthField f in CarSynthSpec.Fields)
            if (f.Key is "squeal" or "squealHz" or "scrub" or "kerb" or "loose" or "brakes" or "rattle" or "thump")
                t.Slider(f.Label, f.Min, f.Max, () => f.Get(road.Contact), v => f.Set(road.Contact, v));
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
