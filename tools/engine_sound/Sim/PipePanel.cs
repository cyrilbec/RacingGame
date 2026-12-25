using RacingGame.Audio;

namespace EngineSound.Sim;

/// <summary>Réglages des conduits <c>pipeEngine</c> que le jeu entend ; ce que la physique fournit n'a pas de curseur.</summary>
public sealed partial class SimulatorForm
{
    private void BuildPanel(GameVehicle car)
    {
        PipeEngineSpec p = car.Pipes;
        TunablePanel t = _tunables;
        void Group(string name) => t.Title(name);
        void Slide(string label, double min, double max, Func<double> get, Action<double> set) => t.Slider(label, min, max, get, v => { set(v); Changed(); });
        void Pick(string label, string[] names, int now, Action<int> set) => t.Choice(label, names, now, v => { set(v); Changed(); });
        t.SuspendLayout();
        t.Clear();
        Group("Moteur");
        Slide("Raideur de la bouffée", 0, 3, () => p.BlowdownSharp, v => p.BlowdownSharp = v);
        Slide("Came haute (tr/min, 0 : aucune)", 0, 9000, () => p.HighCamRpm, v => p.HighCamRpm = v);
        Group("Tuyaux");
        Slide("Tubes primaires (m)", .1, 1.6, () => p.HeaderMeters, v => p.HeaderMeters = v);
        Slide("Collecteur (m)", .1, 3, () => p.CollectorMeters, v => p.CollectorMeters = v);
        Slide("Chambre (m)", .05, 1.5, () => p.ChamberMeters, v => p.ChamberMeters = v);
        Slide("Résonance de la chambre", 0, 1.2, () => p.ChamberGain, v => p.ChamberGain = v);
        Slide("Sortie (m)", .1, 4, () => p.TailMeters, v => p.TailMeters = v);
        Slide("Silencieux", 0, 1, () => p.Muffler, v => p.Muffler = v);
        Slide("Admission (m)", .05, 1, () => p.IntakeMeters, v => p.IntakeMeters = v);
        Slide("Écart entre les bancs", -1, 1, () => p.BankBalance, v => p.BankBalance = v);
        Pick("Clapet", ["toujours ouvert", "toujours fermé", "selon le régime"], (int)p.Valve, v => p.Valve = (PipeValve)v);
        Slide("Ouverture du clapet (tr/min)", 1000, 9000, () => p.ValveRpm, v => p.ValveRpm = v);
        Group("Détonations du moteur");
        Slide("Quantité", 0, 1, () => p.Pops, v => p.Pops = v);
        Slide("Fréquence", 0, 4, () => p.PopRate, v => p.PopRate = v);
        Slide("Coups de canon", 0, 1, () => p.PopBang, v => p.PopBang = v);
        Slide("Claquements par détonation", 1, 6, () => p.PopSub, v => p.PopSub = v);
        Slide("Étalement (ms)", 1, 60, () => p.PopSpreadMs, v => p.PopSpreadMs = v);
        Slide("Sécheresse", 0, 3, () => p.PopCrack, v => p.PopCrack = v);
        Slide("Force", 0, 3, () => p.PopThump, v => p.PopThump = v);
        Slide("Coup sourd", 0, 2, () => p.PopWhump, v => p.PopWhump = v);
        Slide("Hauteur", .3, 3, () => p.PopPitch, v => p.PopPitch = v);
        Slide("Souffle", 0, 3, () => p.PopBright, v => p.PopBright = v);
        Slide("Note", -1, 1, () => p.PopTone, v => p.PopTone = v);
        Group("Air comprimé");
        Pick("Type", ["atmosphérique", "turbo", "compresseur"], (int)p.Induction, v => p.Induction = (PipeInduction)v);
        Slide("Pression (bar)", 0, 3, () => p.Boost, v => p.Boost = v);
        Slide("Sifflement", 0, 2, () => p.Whine, v => p.Whine = v);
        Slide("Hauteur du sifflement", .3, 2, () => p.WhinePitch, v => p.WhinePitch = v);
        Pick("Décharge", ["aucune", "franche", "pompage"], (int)p.BlowOff, v => p.BlowOff = (PipeBlowOff)v);
        Slide("Niveau de la décharge", 0, 2, () => p.BlowOffLevel, v => p.BlowOffLevel = v);
        Slide("Sifflement électrique", 0, 1, () => p.ElectricWhine, v => p.ElectricWhine = v);
        Group("Transmission");
        Slide("Sifflement des pignons", 0, 2, () => p.GearWhine, v => p.GearWhine = v);
        Slide("Part de l'arbre d'entrée", 0, 1, () => p.GearWhineInput, v => p.GearWhineInput = v);
        Group("Micro et habitacle");
        Slide("Micro : sorties (0), moteur (1)", 0, 1, () => p.Mic, v => p.Mic = v);
        Slide("Résonances de l'habitacle", 0, 1, () => p.Cabin, v => p.Cabin = v);
        Slide("Grondement", 0, 5, () => p.Body, v => p.Body = v);
        Slide("Pièce", 0, 1.5, () => p.Room, v => p.Room = v);
        Slide("Saturation du micro", 0, .9, () => p.Clip, v => p.Clip = v);
        Group("Compléments (touche J ; jamais enregistrés)");
        void Extra(string label, Func<PipeRealism, double> get, Action<PipeRealism, double> set) => Slide(label, 0, 2, () => get(_extra), v => set(_extra, v));
        Extra("Ondes raidies en charge (rauque)", r => r.Shock, (r, v) => r.Shock = v);
        Extra("Gaz chauds : l'accord monte en charge", r => r.Heat, (r, v) => r.Heat = v);
        Extra("Cylindres inégaux (grondement)", r => r.Uneven, (r, v) => r.Uneven = v);
        Extra("Mécanique : soupapes, injecteurs, chaîne", r => r.Mechanics, (r, v) => r.Mechanics = v);
        Extra("Souffle à la sortie", r => r.Jet, (r, v) => r.Jet = v);
        Extra("Garnitures qui vibrent", r => r.Trim, (r, v) => r.Trim = v);
        Extra("Largeur : retard entre les oreilles", r => r.Width, (r, v) => r.Width = v);
        Group("Écoute (jamais enregistrée)");
        Listening l = _sim.Listening;
        t.Slider("Tour de la voiture : derrière (0°), devant (180°)", -180, 180, () => l.Angle, v => l.Angle = v);
        t.Slider("Distance à l'extérieur (m)", 3, 80, () => l.Radius, v => l.Radius = v);
        t.Slider("Volume", 0, 1, () => _sim.Volume, v => _sim.Volume = v);
        RoadPanel();
        t.ResumeLayout();
    }
}
