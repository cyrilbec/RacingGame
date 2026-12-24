using RacingGame.Audio;

namespace EngineSound.Sim;

/// <summary>Réglages d'une voiture de référence : tous ceux du modèle, appliqués entre deux tampons audio.</summary>
public sealed partial class SimulatorForm
{
    private PipeEngineSpec? _pipe;
    /// <summary>Compléments au modèle du site, et leur mise en service ; hors service, le son est celui du site.</summary>
    private readonly PipeRealism _extra = PipeRealism.Suggested();
    private bool _extraOn;

    private void ApplyExtra()
    {
        PipeRealism r = _extraOn ? new() { Shock = _extra.Shock, Heat = _extra.Heat, Uneven = _extra.Uneven, Mechanics = _extra.Mechanics, Jet = _extra.Jet, Trim = _extra.Trim, Width = _extra.Width } : new();
        _sim.ChangePipe(s => s.Realism = r);
    }

    private void LoadPipe(string id)
    {
        PipeEngineSpec spec = PipeReference.Load(_project, id);
        EnginePreset preset = PipeReference.Preset(spec);
        (_id, _pipe, _preset, _data) = (id, spec, preset, PipeReference.Data(spec));
        _sim.Load(spec);
        ApplyExtra();
        _sim.Road.Bumps = 0;
        BuildPipePanel(spec);
        _message.Text = $"{spec.Name}. Même calcul que le site, échantillon par échantillon. Appuyez sur Entrée pour démarrer.";
    }

    private void BuildPipePanel(PipeEngineSpec p)
    {
        _view.SetEngine(_preset.Spec, _data, _preset.Name);
        TunablePanel t = _tunables;
        void Group(string name) => t.Title(name);
        void Slide(string label, double min, double max, Func<double> get, Action<PipeEngineSpec, double> set) => t.Slider(label, min, max, get, v => _sim.ChangePipe(s => set(s, v)));
        void Pick(string label, string[] names, int now, Action<PipeEngineSpec, int> set) => t.Choice(label, names, now, v => _sim.ChangePipe(s => set(s, v)));
        t.SuspendLayout();
        t.Clear();
        Group("Au-delà du site (touche J ; 0 : comme le site)");
        void Extra(string label, Func<PipeRealism, double> get, Action<PipeRealism, double> set) => t.Slider(label, 0, 2, () => get(_extra), v => { set(_extra, v); ApplyExtra(); });
        Extra("Ondes raidies en charge (rauque)", r => r.Shock, (r, v) => r.Shock = v);
        Extra("Gaz chauds : l'accord monte en charge", r => r.Heat, (r, v) => r.Heat = v);
        Extra("Cylindres inégaux (grondement)", r => r.Uneven, (r, v) => r.Uneven = v);
        Extra("Mécanique : soupapes, injecteurs, chaîne", r => r.Mechanics, (r, v) => r.Mechanics = v);
        Extra("Souffle à la sortie", r => r.Jet, (r, v) => r.Jet = v);
        Extra("Garnitures qui vibrent", r => r.Trim, (r, v) => r.Trim = v);
        Extra("Largeur : retard entre les oreilles", r => r.Width, (r, v) => r.Width = v);
        Group("Moteur");
        Slide("Ralenti (tr/min)", 400, 4500, () => p.IdleRpm, (s, v) => s.IdleRpm = Math.Min(v, s.RedlineRpm - 500));
        Slide("Régime maximal (tr/min)", 5000, 20000, () => p.RedlineRpm, (s, v) => { s.RedlineRpm = Math.Max(v, s.IdleRpm + 500); });
        Slide("Couple maximal (Nm)", 50, 1500, () => p.PeakTorqueNm, (s, v) => s.PeakTorqueNm = v);
        Slide("Inertie (kg·m²)", .03, .8, () => p.InertiaKgM2, (s, v) => s.InertiaKgM2 = v);
        Pick("Limiteur", ["coupures sèches", "régime retenu"], (int)p.Limiter, (s, v) => s.Limiter = (PipeLimiter)v);
        Slide("Durée d'une coupure (s)", .01, .2, () => p.LimiterCutSeconds, (s, v) => s.LimiterCutSeconds = v);
        Slide("Ralenti irrégulier", 0, 3, () => p.IdleRough, (s, v) => s.IdleRough = v);
        Slide("Croisement des cames", 0, 1.5, () => p.CamOverlap, (s, v) => s.CamOverlap = v);
        Slide("Raideur de la bouffée", 0, 3, () => p.BlowdownSharp, (s, v) => s.BlowdownSharp = v);
        Slide("Came haute (tr/min, 0 : aucune)", 0, 9000, () => p.HighCamRpm, (s, v) => s.HighCamRpm = v);
        Group("Tuyaux");
        Slide("Tubes primaires (m)", .1, 1.6, () => p.HeaderMeters, (s, v) => s.HeaderMeters = v);
        Slide("Collecteur (m)", .1, 3, () => p.CollectorMeters, (s, v) => s.CollectorMeters = v);
        Slide("Chambre (m)", .05, 1.5, () => p.ChamberMeters, (s, v) => s.ChamberMeters = v);
        Slide("Résonance de la chambre", 0, 1.2, () => p.ChamberGain, (s, v) => s.ChamberGain = v);
        Slide("Sortie (m)", .1, 4, () => p.TailMeters, (s, v) => s.TailMeters = v);
        Slide("Silencieux", 0, 1, () => p.Muffler, (s, v) => s.Muffler = v);
        Slide("Admission (m)", .05, 1, () => p.IntakeMeters, (s, v) => s.IntakeMeters = v);
        Slide("Écart entre les bancs", -1, 1, () => p.BankBalance, (s, v) => s.BankBalance = v);
        Pick("Clapet", ["toujours ouvert", "toujours fermé", "selon le régime"], (int)p.Valve, (s, v) => s.Valve = (PipeValve)v);
        Slide("Ouverture du clapet (tr/min)", 1000, 9000, () => p.ValveRpm, (s, v) => s.ValveRpm = v);
        Group("Détonations du moteur");
        Slide("Quantité", 0, 1, () => p.Pops, (s, v) => s.Pops = v);
        Slide("Fréquence", 0, 4, () => p.PopRate, (s, v) => s.PopRate = v);
        Slide("Coups de canon", 0, 1, () => p.PopBang, (s, v) => s.PopBang = v);
        Slide("Claquements par détonation", 1, 6, () => p.PopSub, (s, v) => s.PopSub = v);
        Slide("Étalement (ms)", 1, 60, () => p.PopSpreadMs, (s, v) => s.PopSpreadMs = v);
        Slide("Sécheresse", 0, 3, () => p.PopCrack, (s, v) => s.PopCrack = v);
        Slide("Force", 0, 3, () => p.PopThump, (s, v) => s.PopThump = v);
        Slide("Coup sourd", 0, 2, () => p.PopWhump, (s, v) => s.PopWhump = v);
        Slide("Hauteur", .3, 3, () => p.PopPitch, (s, v) => s.PopPitch = v);
        Slide("Souffle", 0, 3, () => p.PopBright, (s, v) => s.PopBright = v);
        Slide("Note", -1, 1, () => p.PopTone, (s, v) => s.PopTone = v);
        Group("Air comprimé");
        Pick("Type", ["atmosphérique", "turbo", "compresseur"], (int)p.Induction, (s, v) => s.Induction = (PipeInduction)v);
        Slide("Pression (bar)", 0, 3, () => p.Boost, (s, v) => s.Boost = v);
        Slide("Temps de réponse (s)", .05, 3, () => p.LagSeconds, (s, v) => s.LagSeconds = v);
        Slide("Sifflement", 0, 2, () => p.Whine, (s, v) => s.Whine = v);
        Slide("Hauteur du sifflement", .3, 2, () => p.WhinePitch, (s, v) => s.WhinePitch = v);
        Pick("Décharge", ["aucune", "franche", "pompage"], (int)p.BlowOff, (s, v) => s.BlowOff = (PipeBlowOff)v);
        Slide("Niveau de la décharge", 0, 2, () => p.BlowOffLevel, (s, v) => s.BlowOffLevel = v);
        Slide("Sifflement électrique", 0, 1, () => p.ElectricWhine, (s, v) => s.ElectricWhine = v);
        Group("Transmission");
        Slide("Rapport de pont", 1.5, 9, () => p.FinalDrive, (s, v) => s.FinalDrive = v);
        Slide("Masse (kg)", 150, 3000, () => p.MassKg, (s, v) => s.MassKg = v);
        Slide("Adhérence", .5, 3, () => p.Grip, (s, v) => s.Grip = v);
        Slide("Ouverture de l'embrayage au passage (s)", .01, .4, () => p.ShiftSeconds, (s, v) => s.ShiftSeconds = v);
        Slide("Reprise de l'embrayage (s)", .02, 1, () => p.EngageSeconds, (s, v) => s.EngageSeconds = v);
        Slide("Raideur de l'arbre", 2, 60, () => p.ShaftStiffness, (s, v) => s.ShaftStiffness = v);
        Slide("Jeu de la transmission (°)", 0, 8, () => p.ShaftLashDeg, (s, v) => s.ShaftLashDeg = v);
        Slide("Amortissement de l'arbre", 0, 1, () => p.ShaftDamping, (s, v) => s.ShaftDamping = v);
        Slide("Sifflement des pignons", 0, 2, () => p.GearWhine, (s, v) => s.GearWhine = v);
        Slide("Part de l'arbre d'entrée", 0, 1, () => p.GearWhineInput, (s, v) => s.GearWhineInput = v);
        Group("Micro et habitacle");
        Slide("Micro : sorties (0), moteur (1)", 0, 1, () => p.Mic, (s, v) => s.Mic = v);
        Slide("Résonances de l'habitacle", 0, 1, () => p.Cabin, (s, v) => s.Cabin = v);
        Slide("Grondement", 0, 5, () => p.Body, (s, v) => s.Body = v);
        Slide("Pièce", 0, 1.5, () => p.Room, (s, v) => s.Room = v);
        Slide("Vent et pneus", 0, 2, () => p.Wind, (s, v) => s.Wind = v);
        Slide("Saturation du micro", 0, .9, () => p.Clip, (s, v) => s.Clip = v);
        t.Slider("Volume", 0, 1, () => _sim.PipeVolume, v => _sim.PipeVolume = v);
        RoadPanel();
        t.ResumeLayout();
    }

    /// <summary>Touches dont l'effet change avec une voiture de référence ; faux : traitement habituel.</summary>
    private bool PipeKey(Keys key, bool press)
    {
        if (_pipe is null) return false;
        switch (key)
        {
            case Keys.L: if (press) _sim.ToggleLaunch(); return true;
            case Keys.C: if (press) _sim.ChangePipe(s => s.Scene = (PipeScene)(((int)s.Scene + 1) % 3)); return true;
            case Keys.T: if (press) _sim.ChangePipe(s => s.Tunnel = !s.Tunnel); return true;
            case Keys.P: if (press) _sim.ChangePipe(s => s.TractionControl = !s.TractionControl); return true;
            case Keys.M: if (press) _sim.ChangePipe(s => s.Limiter = s.Limiter == PipeLimiter.Bang ? PipeLimiter.Hold : PipeLimiter.Bang); return true;
            case Keys.J: if (press) { _extraOn = !_extraOn; ApplyExtra(); } return true;
            case Keys.H or Keys.K: return true;
            default: return false;
        }
    }

    private void PipeLamps(PipeEngineSpec p, in SimulatorState state)
    {
        string view = p.Scene switch { PipeScene.Onboard => "à bord, comme sur le site", PipeScene.Oval => $"anneau, à {state.Distance:0} m", _ => $"passage devant le micro, à {state.Distance:0} m" };
        _view.Data.Lamps =
        [
            ("Entrée", "moteur", state.Running), ("", "coupure", state.Cut && state.Running), ("L", "départ", _sim.Launching), ("G", "boîte auto", _sim.Input.AutoGearbox),
            ("P", "antipatinage", p.TractionControl), ("", "patinage retenu", state.Traction), ("M", "limiteur doux", p.Limiter == PipeLimiter.Hold), ("", "clapet ouvert", state.Valve > .5),
            ("T", "tunnel", p.Tunnel), ("N", "pneus et chocs", _sim.Road.Enabled), ("J", "au-delà du site", _extraOn), ("R", "enregistrement", _sim.Recording), ("", "manette", _pad.Connected)
        ];
        _view.Data.Status = $"vue d'écoute (C) : {view}" + AudioStatus();
    }
}
