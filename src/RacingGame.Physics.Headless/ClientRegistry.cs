namespace RacingGame.Physics.Headless;

/// <summary>Un client du contrat d'hôte : langage de son lecteur, racines relatives au dépôt, fichiers exclus de toute preuve de lecture.</summary>
internal sealed record ClientSource(string Name, string Language, IReadOnlyList<string> Roots, IReadOnlyList<string> ExcludedFiles);

/// <summary>
/// Plan 84 : seul endroit des contrôles de couverture qui nomme les moteurs. Un nouveau client = une entrée ici, et un
/// <see cref="IClientReader"/> si son langage est nouveau.
/// </summary>
internal static class ClientRegistry
{
    internal static IReadOnlyList<ClientSource> All { get; } =
    [
        new("Godot", "cs", ["src/clients/RacingGame.Client.Godot"], []),
        // RacingViewReadout.cpp journalise la vue : une valeur qui n'y est que recopiée n'est pas utilisée par le jeu.
        new("Unreal", "cpp", ["src/clients/RacingGame.Client.Unreal/Source", "tools/unreal"], ["RacingViewReadout.cpp"]),
    ];

    /// <summary>
    /// Champs de FrameView qu'un client ne lit pas : client, puis chemin depuis le bloc et raison « plan 84, prompt NN : … ».
    /// Le prompt nommé retire l'entrée.
    /// </summary>
    internal static IReadOnlyDictionary<string, Dictionary<string, string>> NotRead { get; } = new Dictionary<string, Dictionary<string, string>>
    {
        ["Godot"] = [],
        ["Unreal"] = new(
        [
            .. Pending("plan 84, prompt 04 : météo, aspect appliqué par le jeu",
                "Weather.Look.SunEnergy Weather.Look.AmbientColor Weather.Look.AmbientEnergy Weather.Look.BackgroundEnergy Weather.Look.FogColor " +
                "Weather.Look.FogSkyAffect Weather.Look.AdjustmentEnabled"),
            .. Pending("plan 84, prompt 05 : caméra libre",
                "Camera.FreeFlying Camera.FreeDistanceMeters Camera.FreeElevationDegrees Camera.FreePivot"),
            .. Pending("plan 84, prompt 04 : affichage dans le panneau de télémétrie",
                "Wheels.SteerRadians Inputs.Steering01 Dynamics.EngineRpm Dynamics.Gear Dynamics.BackfireActive Dynamics.BrakeLightOn " +
                "Dynamics.Motion.SpecificForce Dynamics.Motion.Velocity Dynamics.Motion.IsValid Tyres.PressureBar Tyres.BrakeDiscTemperatureC " +
                "Tyres.Cells Tyres.Emissions.RubberSmokeKg Tyres.Emissions.SteamKg Tyres.Emissions.WaterSprayKg Tyres.Emissions.SoilDustKg " +
                "Tyres.Emissions.SoilDebrisKg Tyres.Emissions.EjectionVelocity Tyres.Emissions.Surface Stage.ElapsedSeconds Stage.DeltaSeconds " +
                "Stage.BestSeconds Stage.Progress01 Stage.CheckpointsPassed Stage.CheckpointCount Stage.State Stage.HasDelta Stage.HasBest " +
                "Replay.StageProgress Weather.RainRateMmPerHour Weather.HudTrend Weather.HudWaterLevel Weather.TireCompound Weather.HudVisible " +
                "Weather.CloudCover01 Weather.AirTemperatureC WeatherFx.RainStreakMeters Surface.WaterFilm.RainGain Surface.WaterFilm.FlowGain " +
                "Surface.WaterFilm.MergeGain SprayCars.Wheels.BowKgPerS SprayCars.Wheels.JetKgPerS SprayCars.Velocity SprayPuffs.Car " +
                "Effects.Spawns.Smoke Effects.Spawns.Steam Effects.Spawns.Dust Effects.Spawns.Debris Effects.Spawns.Grass Effects.Spawns.Sheets " +
                "Effects.Spawns.Clods Effects.Styles.GrainKg Effects.Styles.SizeMeters Effects.Styles.GrassGrainKg Effects.SprayPuffSpawn " +
                "Effects.SprayBowSpawns Effects.SprayJetSpawns DashScreen.PageCount DashScreen.Slots.Text DashScreen.Slots.Value " +
                "DashScreen.Slots.Present Ffb.OverBudgetBatches View.ViewMotionPercent View.Mirrors.Custom BodyAnchors.Hood Scatter.ChunkCount " +
                "Scatter.MarbleCount Scatter.DebrisCount"),
        ]),
    };

    private static IEnumerable<KeyValuePair<string, string>> Pending(string reason, string paths) =>
        paths.Split(' ').Select(path => KeyValuePair.Create(path, reason));
}
