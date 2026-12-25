using System.Reflection;
using System.Reflection.Emit;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Architecture.Tests;

/// <summary>
/// Le son du moteur découle de la physique : il ne connaît ni les passages de rapport ni les commandes, personne d'autre que le solveur
/// n'écrit ce qu'il entend, le régime ne sort que du bilan des couples, et rien n'est joué d'un enregistrement. Le pendant
/// dynamique est <c>SonSuitLaPhysiqueTests</c> (Audio.Tests).
/// </summary>
public sealed class SonSansTricheTests
{
    private static readonly Assembly Physique = Assembly.Load("RacingGame.Physics"), Son = Assembly.Load("RacingGame.Audio");
    private static readonly Assembly[] Jeu = [Physique, Son, .. new[] { "Session", "AI", "Controls", "ForceFeedback", "Frontend", "Host" }.Select(n => Assembly.Load("RacingGame." + n))];

    private static Type Echantillon => Physique.GetType("RacingGame.Physics.Contracts.DrivelineSample", true)!;
    private static Type Conducteur => Son.GetType("RacingGame.Audio.PipeDrive", true)!;

    [Fact(DisplayName = "son sans triche : la voix du moteur ne lit de la physique que l'échantillon de transmission")]
    public void La_voix_ne_lit_que_l_echantillon()
    {
        string[] permis = ["DrivelineSample", "CylinderStrengths"];
        Type[] voix = [.. Son.GetTypes().Where(t => !t.IsNested && Regex.IsMatch(t.Name, "^(Pipe|Driveline|StepReader)"))];
        Assert.Contains(voix, t => t.Name == "PipeEngine");
        Assert.Contains(voix, t => t.Name == "DrivelineFeed");
        Assert.Contains(voix, t => t.Name == "PipeEngineVoice");
        string[] ecarts = [.. CitesPar(voix).Where(c => c.Cite.Assembly == Physique && !permis.Contains(c.Cite.Name)).Select(c => $"{c.Ou} → {c.Cite.Name}").Distinct()];
        Assert.True(ecarts.Length == 0, $"le moteur sonore lit autre chose que DrivelineSample : {string.Join(", ", ecarts)}");
    }

    [Fact(DisplayName = "son sans triche : aucun son ne connaît les phases d'un passage, le coup de gaz ni les commandes du pilote")]
    public void Le_son_ignore_les_passages()
    {
        string[] interdits = ["GearShiftPhase", "GearChangeTelemetry", "GearChangeSpecs", "GearShiftTuning", "GearEngagementRefusal", "GearboxKind", "DriverInputs"];
        foreach (string nom in interdits.Except(["GearboxKind"])) Assert.Contains(Physique.GetTypes(), t => t.Name == nom);
        string[] ecarts = [.. CitesPar(Son.GetTypes().Where(t => !t.IsNested)).Where(c => interdits.Contains(c.Cite.Name)).Select(c => $"{c.Ou} → {c.Cite.Name}").Distinct()];
        Assert.True(ecarts.Length == 0, $"un son réagit à la commande et non à la physique : {string.Join(", ", ecarts)}");
    }

    [Fact(DisplayName = "son sans triche : seul le solveur remplit l'échantillon ; la session n'y met que le numéro de tentative")]
    public void Seul_le_solveur_remplit_l_echantillon()
    {
        string[] ecritures = Ecritures(Jeu.SelectMany(a => a.GetTypes()), f => f.DeclaringType == Echantillon);
        string[] ecarts = [.. ecritures.Where(e => !e.StartsWith("PowertrainModel.ReadDriveline:", StringComparison.Ordinal) && e != "PhysicsSession.PublishDriveline:Attempt")];
        Assert.Contains("PowertrainModel.ReadDriveline:EngineRpm", ecritures);
        Assert.True(ecarts.Length == 0, $"échantillon du son modifié hors du solveur : {string.Join(", ", ecarts)}");
    }

    [Fact(DisplayName = "son sans triche : le régime, l'entrée de boîte et le couple des arbres ne sortent que de l'intégration de la transmission")]
    public void Le_regime_vient_des_couples()
    {
        Type moteur = Physique.GetType("RacingGame.Physics.Components.Drivetrain.PowertrainModel", true)!;
        string[] champs = ["_engineRpm", "_transmissionInputSpeed", "_shaftTorque"];
        // Remise à zéro, rechargement d'un état, pas de la transmission et borne numérique : rien d'autre.
        string[] permis = ["ResetEngine", "ResetDrivetrain", "Load", "LoadDrivetrain", "StepDrivetrain", "CompleteEngineStep"];
        string[] ecritures = Ecritures(Physique.GetTypes(), f => f.DeclaringType == moteur && champs.Contains(f.Name));
        foreach (string champ in champs) Assert.Contains($"PowertrainModel.StepDrivetrain:{champ}", ecritures);
        string[] ecarts = [.. ecritures.Where(e => !permis.Contains(e.Split('.')[1].Split(':')[0]))];
        Assert.True(ecarts.Length == 0, $"grandeur imposée au lieu d'être intégrée : {string.Join(", ", ecarts)}");
    }

    [Fact(DisplayName = "son sans triche : le moteur sonore n'est conduit que par la file de la physique")]
    public void Un_seul_conducteur()
    {
        // Stopped : à l'arrêt tant que rien ne conduit. SteadyDrive : régime constant qui mesure le niveau au chargement, jamais entendu.
        string[] permis = ["DrivelineFeed", "Stopped", "SteadyDrive"];
        string[] trouves = [.. Jeu.SelectMany(a => a.GetTypes()).Where(t => t.IsSubclassOf(Conducteur)).Select(t => t.Name).Order(StringComparer.Ordinal)];
        Assert.Equal(permis.Order(StringComparer.Ordinal), trouves);

        string[] ecarts = [.. from type in Son.GetTypes()
            from methode in LecteurIl.Methodes(type)
            from c in LecteurIl.Citations(methode)
            where c.Membre is MethodInfo m && m.DeclaringType == Conducteur && m.Name.StartsWith("set_", StringComparison.Ordinal)
                && type != Conducteur && !permis.Contains(type.Name)
            select $"{type.Name}.{methode.Name}:{c.Membre.Name}"];
        Assert.True(ecarts.Length == 0, $"grandeur de la physique réécrite côté son : {string.Join(", ", ecarts)}");
    }

    [Fact(DisplayName = "son sans triche : aucun enregistrement dans les sources ni dans le contenu, aucun son chargé d'un fichier")]
    public void Aucun_enregistrement()
    {
        string[] sons = [".wav", ".ogg", ".mp3", ".flac", ".bank", ".fsb", ".aif", ".aiff", ".opus"];
        string depot = TestPaths.Repository;
        EnumerationOptions options = new() { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        string[] fichiers = [.. new[] { "content", "src" }.SelectMany(d => Directory.EnumerateFiles(Path.Combine(depot, d), "*", options))
            .Where(f => sons.Contains(Path.GetExtension(f).ToLowerInvariant()) && !EstSortie(f)).Select(f => Path.GetRelativePath(depot, f))];
        Assert.True(fichiers.Length == 0, $"enregistrements : {string.Join(", ", fichiers.Take(10))}");

        // FmodVoiceRecorder ouvre un tampon vide pour écouter le micro du joueur.
        string[] chargements = [.. new[] { "RacingGame.Audio", "RacingGame.Audio.Fmod" }
            .SelectMany(p => Directory.EnumerateFiles(Path.Combine(depot, "src", p), "*.cs", options))
            .Where(f => !EstSortie(f) && !f.Contains($"{Path.DirectorySeparatorChar}Bindings{Path.DirectorySeparatorChar}") && Path.GetFileName(f) != "FmodVoiceRecorder.cs")
            .Where(f => Regex.IsMatch(FrontiereDoublonsScenarios.StripComments(f, File.ReadAllText(f)), @"\b(createSound|createStream|loadBank\w*|loadSampleData)\s*\("))
            .Select(f => Path.GetRelativePath(depot, f))];
        Assert.True(chargements.Length == 0, $"son chargé au lieu d'être calculé : {string.Join(", ", chargements)}");
    }

    [Fact(DisplayName = "son sans triche : vehicle.json ne règle que des grandeurs simples, jamais une courbe de passage ni un effet de passage du moteur")]
    public void Aucune_courbe_de_passage()
    {
        JsonNode schema = JsonNode.Parse(File.ReadAllText(Path.Combine(TestPaths.Repository, "content", "vehicles", "vehicle.schema.json")))!;
        JsonObject passages = Propriete(schema, "physics", "gearbox", "shiftDynamics");
        string[] courbes = [.. Cles(passages).Where(c => c.Noeud["type"] is { } type && type.ToJsonString().Contains("array")).Select(c => c.Nom)];
        Assert.True(Cles(passages).Count() > 10, "shiftDynamics introuvable dans le schéma");
        Assert.True(courbes.Length == 0, $"courbe imposée à un passage : {string.Join(", ", courbes)}");

        JsonObject moteur = Propriete(schema, "audio", "pipeEngine");
        string[] effets = [.. Cles(moteur).Select(c => c.Nom).Where(n => Regex.IsMatch(n, "blip|shift|clutch|throttle|sample|record|file", RegexOptions.IgnoreCase))];
        Assert.True(Cles(moteur).Count() > 10, "pipeEngine introuvable dans le schéma");
        Assert.True(effets.Length == 0, $"effet de passage réglé dans le son : {string.Join(", ", effets)}");
    }

    private static IEnumerable<(string Ou, Type Cite)> CitesPar(IEnumerable<Type> types) =>
        from racine in types
        from type in LecteurIl.AvecImbriques(racine)
        let champs = type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .SelectMany(f => LecteurIl.Defaits(f.FieldType).Select(t => ($"{type.Name}.{f.Name}", t)))
        let corps = LecteurIl.Methodes(type).SelectMany(m => LecteurIl.TypesCites(m).Select(t => ($"{type.Name}.{m.Name}", t)))
        from cite in champs.Concat(corps)
        select cite;

    /// <summary>Écritures directes, et par adresse (<c>x.Champ *= 2</c>, <c>ref x.Champ</c>) ; la table des allumages se lit elle aussi par adresse.</summary>
    private static string[] Ecritures(IEnumerable<Type> types, Func<FieldInfo, bool> champ) =>
        [.. (from type in types
             from methode in LecteurIl.Methodes(type)
             from c in LecteurIl.Citations(methode)
             where c.Membre is FieldInfo f && champ(f) && (c.Code == OpCodes.Stfld || c.Code == OpCodes.Ldflda && f.Name != "Strengths")
             select $"{type.Name}.{methode.Name}:{c.Membre.Name}").Distinct()];

    private static bool EstSortie(string fichier) =>
        Regex.IsMatch(fichier, @"[\\/](bin|obj|\.godot|Intermediate|Binaries|Saved|DerivedDataCache)[\\/]");

    private static JsonObject Propriete(JsonNode schema, params string[] chemin) =>
        (JsonObject)chemin.Aggregate(schema, (noeud, cle) => noeud["properties"]![cle]!);

    private static IEnumerable<(string Nom, JsonNode Noeud)> Cles(JsonNode noeud) =>
        noeud["properties"] is JsonObject proprietes ? proprietes.SelectMany(p => Cles(p.Value!).Prepend((p.Key, p.Value!))) : [];
}
