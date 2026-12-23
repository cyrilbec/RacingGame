using RacingGame.HeaderGenerator;
using RacingGame.Host;

namespace RacingGame.Harness;

/// <summary>Scénarios « options : », suite : catalogue, écriture et réglages.</summary>
public static partial class OptionsScenarios
{
    // ---- catalogue d'options ----

    public static void Catalogue()
    {
        using Scope scope = new();
        OptionCatalog catalog = OptionCatalog.Open(scope.Content());
        Require(catalog.Groups.SequenceEqual(Groups), "groupes dans l'ordre attendu");
        string[] ids = [.. catalog.Descriptors.Select(d => d.Id)];
        Require(ids.Distinct().Count() == ids.Length, "identifiants uniques");
        Require(ids.SequenceEqual(ExpectedIds), "identifiants dans l'ordre attendu : " + string.Join(", ", ExpectedIds.Except(ids).Concat(ids.Except(ExpectedIds))));
        Require(catalog.GetState("weather.wind").Value.Choice == "FromWeather" && catalog.GetState("weather.winddirection").Value.Number == 45
            && catalog.GetState("weather.windcar").Value.AsBool, "défauts du vent : d'après la météo, 45°, sur la voiture");
        foreach (OptionDescriptor d in catalog.Descriptors)
        {
            Require(Groups.Contains(d.Group) && d.Id.StartsWith(d.Group.Split('-')[0] + ".", StringComparison.Ordinal) && d.Label.Length > 0, d.Id + " : groupe et libellé");
            OptionState state = catalog.GetState(d.Id);
            if (d.Kind is OptionKind.Integer or OptionKind.Real)
                Require(d.Min <= d.Max && d.Step > 0 && state.Value.Number >= d.Min && state.Value.Number <= d.Max || !state.Visible, d.Id + " : bornes et défaut");
            if (d.Kind == OptionKind.Choice && state.Visible)
                Require(state.Choices.Count > 0 && state.Choices.Any(c => c.Id == state.Value.Choice), d.Id + " : défaut parmi les choix");
            if (d.Kind != OptionKind.Choice) Require(state.Choices.Count == 0, d.Id + " : Choices vide hors Choice");
        }
        Require(catalog.GetState("simulation.rate").Value.Choice == HostSettings.DefaultSimulation.FrequencyHz.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "défaut simulation.rate = 1000 Hz");
        Require(catalog.GetState("ffb.rate").Value.Choice == "360", "défaut ffb.rate = 360 Hz");
        foreach ((string id, double max) in FfbMaxima)
        {
            OptionDescriptor d = catalog.Descriptors.Single(x => x.Id == id);
            Require(d.Max <= max, $"{id} : borne haute {d.Max} contenue dans ForceFeedbackSettings.Validate ({max})");
        }
    }

    public static void Ecriture()
    {
        using Scope scope = new();
        DirectoryHostContent content = scope.Content();
        OptionCatalog catalog = OptionCatalog.Open(content);
        Require(catalog.Set("weather.preset", OptionValue.Of(nameof(HostWeatherPreset.Constant))).Status == OptionSetStatus.Applied, "weather.preset Applied");
        Require(catalog.GetState("weather.intensity").Visible && !catalog.GetState("weather.seed").Visible, "intensité visible si Constant, graine cachée");
        Require(catalog.Set("weather.intensity", OptionValue.Of(70)).Status == OptionSetStatus.Applied, "weather.intensity Applied");
        Require(catalog.Set("weather.intensity", OptionValue.Of(500)) is { Status: OptionSetStatus.Clamped, Value.Number: 100 }, "hors bornes → Clamped à 100");
        Require(catalog.Set("weather.intensity", OptionValue.Of(70)).Status == OptionSetStatus.Applied, "retour à 70");
        Require(catalog.Set("weather.seed", OptionValue.Of(5)).Status == OptionSetStatus.Rejected, "option cachée → Rejected");
        Require(catalog.Set("weather.scale", OptionValue.Of("inconnu")).Status == OptionSetStatus.Rejected, "choix inconnu → Rejected");
        Require(catalog.Set("n'existe.pas", OptionValue.Of(1)).Status == OptionSetStatus.Rejected, "id inconnu → Rejected");
        catalog.Set("weather.preset", OptionValue.Of(nameof(HostWeatherPreset.Random)));
        Require(catalog.GetState("weather.seed").Visible && !catalog.GetState("weather.intensity").Visible, "graine visible si Random");
        catalog.Set("weather.seed", OptionValue.Of(1234));
        catalog.Set("session.stage", OptionValue.Of(ReferenceStage));
        catalog.Set("render.quality", OptionValue.Of(nameof(HostRenderQuality.Ultra)));
        catalog.Set("render.display", OptionValue.Of(nameof(HostDisplayMode.Windowed)));
        catalog.Set("simulation.rate", OptionValue.Of("2000"));
        catalog.Flush();
        OptionCatalog reopened = OptionCatalog.Open(content);
        Require(reopened.GetState("weather.seed").Value.Number == 1234
            && reopened.GetState("render.quality").Value.Choice == nameof(HostRenderQuality.Ultra)
            && reopened.GetState("render.display").Value.Choice == nameof(HostDisplayMode.Windowed)
            && reopened.GetState("simulation.rate").Value.Choice == "2000", "réouverture = même valeur (session, weather, render, simulation)");
        Require(reopened.Revision >= 0 && catalog.Revision > 0, "Revision incrémentée par les Set acceptés");
        EffetsRendu();
    }

    /// <summary>Interrupteurs d'effets : défauts actifs, coupure d'un bit relue, bit inconnu conservé.</summary>
    private static void EffetsRendu()
    {
        using Scope scope = new();
        DirectoryHostContent content = scope.Content();
        OptionCatalog catalog = OptionCatalog.Open(content);
        const int All = (1 << 23) - 1;
        Require(Enum.GetValues<HostRenderEffect>().Length == 23, "23 effets");
        foreach (HostRenderEffect e in Enum.GetValues<HostRenderEffect>())
        {
            string id = "render.fx." + e.ToString().ToLowerInvariant();
            OptionDescriptor d = catalog.Descriptors.Single(x => x.Id == id);
            bool expected = e != HostRenderEffect.MotionBlur;
            Require(d.Kind == OptionKind.Toggle && d.Group == "render" && d.Apply == OptionApply.NextStart
                && catalog.GetState(id).Value.AsBool == expected, $"{id} : Toggle render NextStart, actif par défaut sauf flou de mouvement");
        }
        Require(HostSettings.Open(content.UserDataDirectory).RenderEffects == (All & ~(1 << (int)HostRenderEffect.MotionBlur)), "RenderEffects : tous actifs par défaut sauf flou de mouvement");
        Require(catalog.Set("render.fx.ssr", OptionValue.Of(false)).Status != OptionSetStatus.Rejected, "render.fx.ssr coupé");
        catalog.Flush();
        OptionCatalog reopened = OptionCatalog.Open(content);
        Require(!reopened.GetState("render.fx.ssr").Value.AsBool && reopened.GetState("render.fx.ssao").Value.AsBool, "coupure d'un bit relue, les autres intacts");
        string dir = scope.Sub("unknown");
        Require((RenderSettingsFile.Load(dir) with { DisabledEffects = (1 << 30) | (1 << (int)HostRenderEffect.Ssao) }).Save(dir), "écriture du masque");
        HostSettings settings = HostSettings.Open(dir);
        Require(settings.SetRenderEffect(HostRenderEffect.Ssr, false) && settings.SetRenderEffect(HostRenderEffect.Ssao, true), "SetRenderEffect");
        int disabled = RenderSettingsFile.Load(dir).DisabledEffects;
        Require(disabled == ((1 << 30) | (1 << (int)HostRenderEffect.Ssr)), $"bit inconnu conservé, bit ssao rétabli : {disabled:X}");
        Require(settings.RenderEffects == (All & ~(1 << (int)HostRenderEffect.Ssr)), "RenderEffects exclut les bits inconnus");
    }

    public static void ReglagesGraphiques()
    {
        using Scope scope = new();
        string dir = scope.Sub("fins");
        HostSettings settings = HostSettings.Open(dir);
        const HostRenderSetting Scale = HostRenderSetting.ResolutionScale;
        string FileText() => File.ReadAllText(Path.Combine(dir, RenderSettingsFile.FileName));
        Require(settings.RenderSetting(Scale) == HostRenderSettingValues.Auto, "sans fichier : Auto");
        Require(settings.SetRenderSetting(Scale, 85) && HostSettings.Open(dir).RenderSetting(Scale) == 85, "85 écrit puis relu");
        Require(settings.SetRenderSetting(Scale, HostRenderSettingValues.Auto) && !FileText().Contains(nameof(HostRenderSetting.ResolutionScale), StringComparison.Ordinal),
            "Auto retire la clé du JSON");
        File.WriteAllText(Path.Combine(dir, RenderSettingsFile.FileName), """{"version":1,"settings":{"ResolutionScale":33,"Inconnu":5,"SprayRange":40}}""");
        Require(settings.RenderSetting(Scale) == HostRenderSettingValues.Auto, "valeur périmée 33 relue Auto");
        Require(settings.RenderSetting(HostRenderSetting.SprayRange) == 40, "nom inconnu ignoré, les autres relus");
        Require(!settings.SetRenderSetting(Scale, 33), "valeur hors choix refusée");
        Require(RenderSettingTable.Effective(HostRenderSetting.ParticleDensity, HostRenderQuality.Low, HostRenderSettingValues.Auto) == 25, "densité Bas");
        Require(RenderSettingTable.Effective(HostRenderSetting.EmitterCapacity, HostRenderQuality.Ultra, HostRenderSettingValues.Auto) == 200, "capacité Ultra");
        Require(RenderSettingTable.Effective(HostRenderSetting.SprayRange, HostRenderQuality.High, 40) == 40, "le choix prime sur le préréglage");
        Require(RenderSettingTable.OptionId(HostRenderSetting.GodotUpscaler) == "render.set.godot_upscaler", "identifiant d'option");
        Require(Enum.GetValues<HostRenderSetting>().All(s => RenderSettingTable.OptionId(s) == "render.set." + NativeHeaderWriter.Snake(s.ToString())
            && RenderSettingTable.Choices(s).Count > 1), "chaque réglage : identifiant d'après son nom et des choix");
    }

    public static void EcritureProfil()
    {
        using Scope scope = new();
        DirectoryHostContent content = scope.Content();
        OptionCatalog catalog = OptionCatalog.Open(content);
        Require(!catalog.GetState("ffb.lateral").Visible || catalog.GetState("ffb.processor").Visible, "ffb.lateral caché sans UsesMixSettings");
        Require(catalog.Set("ffb.gain", OptionValue.Of(40)).Status == OptionSetStatus.Applied, "ffb.gain Applied");
        Require(catalog.Set("ffb.gain", OptionValue.Of(400)) is { Status: OptionSetStatus.Clamped, Value.Number: 100 }, "ffb.gain hors bornes → Clamped");
        catalog.Set("ffb.gain", OptionValue.Of(40));
        catalog.Set("controls.wheelRange", OptionValue.Of(540));
        catalog.Set("controls.transmission", OptionValue.Of(nameof(RacingGame.Controls.TransmissionMode.Sequential)));
        catalog.Set("view.fov", OptionValue.Of(70));
        catalog.Set("view.motion", OptionValue.Of(35));
        catalog.Set("car.damage", OptionValue.Of(nameof(HostDamageMode.VisualOnly)));
        catalog.Set("view.fov", OptionValue.Of(95));
        Require(catalog.Set("view.resetFov", OptionValue.Of(true)).Status == OptionSetStatus.Applied, "Command exécutée");
        Require(catalog.GetState("view.fov").Value.Number != 95, "view.resetFov ramène le FOV au défaut");
        catalog.Flush();
        OptionCatalog reopened = OptionCatalog.Open(content);
        Require(reopened.GetState("ffb.gain").Value.Number == 40 && reopened.GetState("controls.wheelRange").Value.Number == 540
            && reopened.GetState("controls.transmission").Value.Choice == nameof(RacingGame.Controls.TransmissionMode.Sequential)
            && reopened.GetState("view.motion").Value.Number == 35
            && reopened.GetState("car.damage").Value.Choice == nameof(HostDamageMode.VisualOnly), "réouverture = même valeur (car, view, controls, ffb)");
    }

    /// <summary>Groupe « hud » : commandes, hub de suspension et pneus, application immédiate, mémorisés dans le profil, pneus affichés par défaut.</summary>
    public static void Hud()
    {
        using Scope scope = new();
        DirectoryHostContent content = scope.Content();
        OptionCatalog catalog = OptionCatalog.Open(content);
        string[] ids = [.. catalog.Descriptors.Where(d => d.Group == "hud").Select(d => d.Id)];
        Require(ids.SequenceEqual(["hud.inputs", "hud.suspension", "hud.tyres", "hud.standings"]), "groupe hud : " + string.Join(", ", ids));
        Require(catalog.GroupLabel("hud") == "HUD", "libellé du groupe hud");
        Require(catalog.Descriptors.All(d => d.Group != "controls" || !d.Id.Contains("Hud") && !d.Id.Contains("Hub")), "plus d'option de HUD dans controls");
        Require(catalog.Descriptors.Where(d => d.Group == "hud").All(d => d.Kind == OptionKind.Toggle && d.Apply == OptionApply.Immediate), "hud : interrupteurs à effet immédiat");
        Require(new RacingGame.Controls.ControlProfile().TyresHudEnabled, "un profil sans valeur enregistrée affiche les pneus");
        Require(catalog.GetState("hud.tyres").Value.AsBool && catalog.Controls.TyresHudVisible, "pneus affichés par défaut");
        Require(catalog.Set("hud.tyres", OptionValue.Of(false)).Status == OptionSetStatus.Applied && !catalog.Controls.TyresHudVisible, "pneus masqués, hôte à jour");
        Require(!catalog.GetState("hud.inputs").Value.AsBool && catalog.Set("hud.inputs", OptionValue.Of(true)).Status == OptionSetStatus.Applied
            && catalog.Controls.InputHudVisible, "commandes affichées par l'option");
        catalog.Flush();
        OptionCatalog reopened = OptionCatalog.Open(content);
        Require(!reopened.GetState("hud.tyres").Value.AsBool && reopened.GetState("hud.inputs").Value.AsBool, "réouverture = mêmes valeurs");
        Require(reopened.Set("hud.tyres", OptionValue.Of(true)).Status == OptionSetStatus.Applied && reopened.Controls.TyresHudVisible, "pneus de nouveau affichés");
    }

    /// <summary>Poids de la direction écrit dans le manifeste (<c>cockpit.steeringWeight</c>) ; null si la clé est absente.</summary>
    private static float? ManifestSteeringWeight(string vehicleId)
    {
        string path = Path.Combine(GameHostScenarios.FindClientRoot(), "vehicles", vehicleId, "vehicle.json");
        using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path),
            new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true });
        return document.RootElement.TryGetProperty("physics", out var physics) && physics.TryGetProperty("cockpit", out var cockpit)
            && cockpit.TryGetProperty("steeringWeight", out var weight) ? weight.GetSingle() : null;
    }

    /// <summary>Contenu du dossier du dépôt dont le manifeste d'une voiture est lu sans la clé <c>steeringWeight</c> : une voiture sans poids de direction propre.</summary>
    private sealed class ContentWithoutSteeringWeight(HostContent inner, string vehicleId) : HostContent
    {
        private readonly string _manifest = $"vehicles/{vehicleId}/vehicle.json";
        public override HostEngine Engine => inner.Engine;
        public override string UserDataDirectory => inner.UserDataDirectory;
        public override bool Exists(string path) => inner.Exists(path);
        public override IReadOnlyList<string> ListDirectories(string path) => inner.ListDirectories(path);
        public override bool TryGetDiskPath(string path, out string diskPath) => inner.TryGetDiskPath(path, out diskPath);
        public override byte[] ReadBytes(string path)
        {
            byte[] bytes = inner.ReadBytes(path);
            if (path != _manifest) return bytes;
            string stripped = System.Text.RegularExpressions.Regex.Replace(System.Text.Encoding.UTF8.GetString(bytes), "\"steeringWeight\"\\s*:\\s*[-+0-9.eE]+\\s*,?", "");
            return System.Text.Encoding.UTF8.GetBytes(stripped);
        }
    }

    public static void PoidsDirectionParVoiture()
    {
        const string indy = "indycar_2026_road";
        float indyWeight = ManifestSteeringWeight(indy) ?? throw new InvalidOperationException("poids de la direction : l'IndyCar n'a pas de valeur au manifeste");
        float porscheWeight = ManifestSteeringWeight(ReferenceVehicle) ?? throw new InvalidOperationException("poids de la direction : la Porsche n'a pas de valeur au manifeste");
        using Scope scope = new();
        DirectoryHostContent content = scope.Content();
        OptionCatalog catalog = OptionCatalog.Open(content);
        float profileGain = catalog.Controls.ActiveProfile.Ffb.Settings.NominalGain;
        float Fed() => catalog.Controls.Feedback.Settings.Settings.NominalGain;
        static bool Near(double a, double b) => Math.Abs(a - b) < 1e-4;
        Require(!Near(indyWeight, profileGain) && !Near(porscheWeight, profileGain), "poids de la direction : les valeurs des manifestes diffèrent du gain du profil (sinon le test ne prouve rien)");

        catalog.Set("session.vehicle", OptionValue.Of(indy));
        Require(Near(catalog.GetState("ffb.nominalGain").Value.Number, indyWeight) && Near(Fed(), indyWeight), $"poids de la direction : IndyCar sans valeur stockée = {indyWeight} du manifeste, reçu par le processeur");
        catalog.Set("session.vehicle", OptionValue.Of(ReferenceVehicle));
        Require(Near(catalog.GetState("ffb.nominalGain").Value.Number, porscheWeight) && Near(Fed(), porscheWeight), $"poids de la direction : Porsche sans valeur stockée = {porscheWeight} du manifeste, reçu par le processeur");
        Require(Near(catalog.Controls.ActiveProfile.Ffb.Settings.NominalGain, profileGain), "poids de la direction : le manifeste ne modifie pas le profil");

        catalog.Set("session.vehicle", OptionValue.Of(indy));
        Require(catalog.Set("ffb.nominalGain", OptionValue.Of(0.3)).Status == OptionSetStatus.Applied && Near(Fed(), 0.3), "poids de la direction : écriture IndyCar appliquée au processeur");
        catalog.Set("session.vehicle", OptionValue.Of(ReferenceVehicle));
        Require(Near(catalog.GetState("ffb.nominalGain").Value.Number, porscheWeight) && Near(Fed(), porscheWeight)
            && Near(catalog.Controls.ActiveProfile.Ffb.Settings.NominalGain, profileGain), "poids de la direction : la Porsche garde la valeur de son manifeste, le profil n'est pas modifié");
        catalog.Set("session.vehicle", OptionValue.Of(indy));
        Require(Near(Fed(), 0.3), "poids de la direction : retour sur l'IndyCar, valeur du joueur relue (elle prime sur le manifeste)");

        catalog.Flush();
        catalog.Controls.Cockpit.Flush();
        RacingGame.Controls.VehicleSettingsLibrary library = new RacingGame.Controls.VehicleSettingsStore(content.UserDataDirectory).Load().Library ?? throw new InvalidOperationException("réglages absents");
        Require(library.Get(indy).SteeringWeight == 0.3f && library.Get(ReferenceVehicle).SteeringWeight is null, "poids de la direction : aller-retour JSON de vehicle-settings.json");
        Require(Near(OptionCatalog.Open(content).Controls.ActiveProfile.Ffb.Settings.NominalGain, profileGain), "poids de la direction : profil enregistré inchangé");

        // Une voiture dont le manifeste n'a pas la clé prend le gain du profil.
        using Scope bare = new();
        OptionCatalog without = OptionCatalog.Open(new ContentWithoutSteeringWeight(bare.Content(), ReferenceVehicle));
        float bareProfileGain = without.Controls.ActiveProfile.Ffb.Settings.NominalGain;
        without.Set("session.vehicle", OptionValue.Of(ReferenceVehicle));
        Require(Near(without.GetState("ffb.nominalGain").Value.Number, bareProfileGain) && Near(without.Controls.Feedback.Settings.Settings.NominalGain, bareProfileGain),
            "poids de la direction : voiture sans valeur au manifeste = NominalGain du profil");
    }

    public static void Equivalence()
    {
        using Scope scope = new();
        DirectoryHostContent content = scope.Content();
        OptionCatalog catalog = OptionCatalog.Open(content);
        catalog.Set("weather.preset", OptionValue.Of(nameof(HostWeatherPreset.Constant)));
        catalog.Set("weather.intensity", OptionValue.Of(66));
        catalog.Set("session.stage", OptionValue.Of(ReferenceStage));
        catalog.Set("session.rubber", OptionValue.Of("practice"));
        catalog.Set("view.motion", OptionValue.Of(35));
        catalog.Flush();
        HostSettings settings = HostSettings.Open(content.UserDataDirectory);
        Require(settings.Weather.Intensity == 66, "weather.intensity relue par HostSettings.Weather");
        Require(settings.RubberLevel(ReferenceStage) == .5f, "session.rubber relue par HostSettings.RubberLevel");
    }

    public static void EnPartie()
    {
        using Scope scope = new();
        HostOptions options = new()
        {
            Content = scope.Content(), VehicleId = ReferenceVehicle, StageId = ReferenceStage,
            Log = (level, message) => { if (level == HostLogLevel.Error) Console.Error.WriteLine("host : " + message); },
        };
        using GameHost host = GameHost.Create(options);
        host.Compose();
        int level = host.Settings.Vehicle.AbsLevel ?? 0;
        int target = level == 0 ? 1 : 0;
        Require(host.Options.Set("car.abs", OptionValue.Of(target)).Status == OptionSetStatus.Applied, "car.abs Applied en partie");
        Require(host.Settings.Vehicle.AbsLevel == target, "car.abs change la sélection du solveur comme AbsIncrease");
        Require(host.Options.Set("ffb.gain", OptionValue.Of(40)).Status == OptionSetStatus.Applied && host.Options.GetState("ffb.gain").Value.Number == 40,
            "ffb.gain : gain du profil actif 40");
        Require(!host.Options.IsReadOnly, "le catalogue de la partie n'est jamais en lecture seule");
    }

    public static void ReglageVolant()
    {
        using Scope scope = new();
        HostOptions options = new() { Content = scope.Content(), VehicleId = ReferenceVehicle, StageId = ReferenceStage };
        using GameHost host = GameHost.Create(options);
        host.Compose();
        string? lastNotice = null;
        void Drain()
        {
            while (host.Events.TryDequeueEvent(out HostEvent e))
                if (e.Kind == (int)HostEventKind.Notice) lastNotice = e.Text.Text();
        }
        double before = host.Options.GetState("ffb.nominalGain").Value.Number;
        host.OnSideAction(RacingGame.Controls.ControlActionKind.FfbTuneNext);
        host.OnSideAction(RacingGame.Controls.ControlActionKind.FfbTuneIncrease);
        Drain();
        double after = host.Options.GetState("ffb.nominalGain").Value.Number;
        Require(Math.Abs(after - (before + 0.01)) < 1e-6, $"ffb.nominalGain {before} + 0,01 (obtenu {after})");
        Require(lastNotice == "FFB · Poids de la direction (cette voiture) : " + (before + 0.01).ToString("0.00", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")),
            $"notice « {lastNotice} » (attendu : valeur du manifeste {before:0.00} + 0,01, soit 0,43 pour la Porsche GT3 R)");
        // Borne tenue : 150 pas vers le haut restent à 1.
        for (int i = 0; i < 150; i++) host.OnSideAction(RacingGame.Controls.ControlActionKind.FfbTuneIncrease);
        Require(host.Options.GetState("ffb.nominalGain").Value.Number == 1, "borne haute tenue");
        // Option cachée sautée : sans mixage, ffb.nominalGain, lateral, vertical, longitudinal, steeringSystem, detail, filter sont cachés.
        // Next boucle jusqu'à la première option visible.
        host.OnSideAction(RacingGame.Controls.ControlActionKind.FfbTunePrevious);
        Drain();
        Require(lastNotice is not null && lastNotice.StartsWith("FFB · ", StringComparison.Ordinal), "notice du réglage précédent");
        host.OnSideAction(RacingGame.Controls.ControlActionKind.FfbSettings);
        Drain();
        Require(lastNotice is not null && lastNotice.StartsWith("FFB · ", StringComparison.Ordinal), "FfbSettings annonce le réglage sélectionné");
    }

    // ---- outils ----

    private static string Snapshot(string dir) => string.Join("|", Directory.GetFiles(dir, "*", SearchOption.AllDirectories)
        .Where(f => !f.EndsWith(".lock", StringComparison.Ordinal)).Order(StringComparer.Ordinal).Select(f => f + ":" + new FileInfo(f).Length));

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class FakeProcess : IEngineProcess
    {
        public bool HasExited { get; set; }
        public void Dispose() { }
    }

    /// <summary>Dossier temporaire ; RACINGGAME_USERDATA y pointe jusqu'à la fin du scénario.</summary>
    // ---- oiseaux (plan 64) ----

    public static void Oiseaux()
    {
        using Scope scope = new();
        DirectoryHostContent content = scope.Content();
        string file = Path.Combine(content.UserDataDirectory, HostSettings.WildlifeFileName);
        OptionCatalog catalog = OptionCatalog.Open(content);
        OptionState defaults = catalog.GetState("wildlife.birds");
        Require(defaults.Visible && defaults.Enabled && defaults.Value.Choice == "Normal", "défaut : Normal");
        Require(defaults.Choices.Select(c => c.Id).SequenceEqual(new[] { "None", "Few", "Normal" }), "trois choix : None, Few, Normal");
        Require(!File.Exists(file) && catalog.BuildRequest().Birds == HostBirdDensity.Normal, "sans fichier : Normal, requête Normal");
        Require(catalog.Set("wildlife.birds", OptionValue.Of("Bogus")).Status == OptionSetStatus.Rejected, "choix inconnu refusé");
        Require(catalog.Set("wildlife.birds", OptionValue.Of("None")).Status == OptionSetStatus.Applied, "None appliqué");
        Require(File.Exists(file), "écriture de wildlife-settings.json");
        Require(OptionCatalog.Open(content).GetState("wildlife.birds").Value.Choice == "None", "persisté : relu par un nouveau catalogue");
        Require(OptionCatalog.Open(content).BuildRequest().Birds == HostBirdDensity.None, "requête : None");
        Require(SessionRequest.LoadLast(content).Birds == HostBirdDensity.None, "session-request.json écrit au changement");
        Require(catalog.Set("wildlife.birds", OptionValue.Of("Few")).Status == OptionSetStatus.Applied, "Few appliqué");
        Require(OptionCatalog.Open(content).BuildRequest().Birds == HostBirdDensity.Few, "Few relu et requête");
        File.WriteAllText(file, "{ pas du json");
        Require(OptionCatalog.Open(content).GetState("wildlife.birds").Value.Choice == "Normal", "fichier illisible : Normal");
    }

    private sealed class Scope : IDisposable
    {
        private readonly string? _previous = Environment.GetEnvironmentVariable(HostPaths.UserDataVariable);

        public Scope()
        {
            Root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-options-"));
            Directory.CreateDirectory(Root);
            Environment.SetEnvironmentVariable(HostPaths.UserDataVariable, Root);
        }

        public string Root { get; }

        public string Sub(string name) => Directory.CreateDirectory(Path.Combine(Root, name)).FullName;

        public DirectoryHostContent Content() => new(GameHostScenarios.FindClientRoot(), Sub("godot"));

        public void Dispose()
        {
            Environment.SetEnvironmentVariable(HostPaths.UserDataVariable, _previous);
            try { Directory.Delete(Root, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
