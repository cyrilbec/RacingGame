using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using RacingGame.Controls;
using RacingGame.ForceFeedback;
using RacingGame.Frontend.Settings;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace CarWorkshop;

/// <summary>Un essai : les seules valeurs qui diffèrent du fichier du véhicule et du profil du joueur, par clé de <see cref="Knob"/> ou chemin JSON.</summary>
public sealed class Variant(IEnumerable<KeyValuePair<string, double>>? changes = null)
{
    public SortedDictionary<string, double> Changes { get; } = new((changes ?? []).ToDictionary(c => c.Key, c => c.Value), StringComparer.Ordinal);
    public Variant Copy() => new(Changes);
    public bool SameAs(Variant other) => Changes.SequenceEqual(other.Changes);
    public override string ToString() => Changes.Count == 0 ? "fichier" : string.Join(", ", Changes.Select(c => $"{Short(c.Key)}={JsonPath.Format(c.Value)}"));
    public static string Short(string key) => key.Replace("physics.steering.", "").Replace("physics.suspension.", "").Replace("physicsModel.", "").Replace("physics.", "");

    /// <summary>« chemin=valeur » ; la clé peut être celle d'un réglage connu, abrégée.</summary>
    public static (string Key, double Value) Parse(string text)
    {
        int equal = text.IndexOf('=');
        if (equal < 1 || !double.TryParse(text[(equal + 1)..].Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture, out double value))
            throw new ArgumentException($"« {text} » : attendu réglage=valeur.");
        return (Knob.Resolve(text[..equal]), value);
    }
}

/// <summary>Un essai prêt à rouler : solveur et traitement du retour de force.</summary>
public sealed record Built(VehicleConfiguration Physics, VehicleSpecs Specs, SteeringSystemSpecs? System, ForceFeedbackSettings Settings)
{
    /// <summary>Copie sans ABS, sans antipatinage : les essais qui cherchent la glisse.</summary>
    public Built WithoutAids()
    {
        VehicleSpecs specs = Specs;
        (specs.Abs, specs.TractionControl) = (null, null);
        return this with { Specs = specs };
    }
}

/// <summary>Réglages du joueur appliqués par-dessus la voiture, comme en jeu.</summary>
public sealed record Player(ForceFeedbackSettings Settings, int GainPercent, int FfbHz)
{
    public static Player Neutral { get; } = new(new ForceFeedbackSettings(), 100, 1000);

    /// <summary>Profil actif du jeu, lu sans jamais être écrit ; réglages neutres sans profil.</summary>
    public static Player Load()
    {
        try
        {
            if (new ProfileStore(Path.Combine(Project.UserData, "controls")).Load().Library?.ActiveProfile.Ffb is not { } ffb) return Neutral;
            return new(ffb.EffectiveSettings, ffb.Gain, SimulationSettings.Load(Project.UserData).ForceFeedbackHz);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { return Neutral; }
    }
}

/// <summary>Le <c>vehicle.json</c> d'une voiture, lu une fois et décliné en essais.</summary>
public sealed class VehicleFile
{
    private string _text;
    private JsonNode _root;

    /// <param name="path">Fichier à régler ; nul : celui du dépôt de l'outil.</param>
    public VehicleFile(string id, string? path = null)
    {
        (Id, FilePath) = (id, path ?? Project.VehicleFile(id));
        (_text, _root) = Load();
        Name = _root["displayName"]?.GetValue<string>() ?? id;
    }

    public string Id { get; }
    public string FilePath { get; }
    public string Name { get; }

    private (string, JsonNode) Load()
    {
        string text = File.ReadAllText(FilePath);
        return (text, JsonNode.Parse(text, null, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })!);
    }

    /// <summary>Relit le fichier ; vrai si son texte a changé. Un fichier illisible lève et laisse la version précédente.</summary>
    public bool Reload()
    {
        var (text, root) = Load();
        if (text == _text) return false;
        using (MemoryStream check = new(Encoding.UTF8.GetBytes(text))) VehicleConfigLoader.LoadPackage(check);
        (_text, _root) = (text, root);
        return true;
    }

    /// <summary>Valeur du fichier ; nulle si le véhicule n'a pas ce champ.</summary>
    public double? Read(string path) => JsonPath.Read(_root, path);

    public Built Build(Variant variant, Player player)
    {
        JsonNode root = _root.DeepClone();
        ForceFeedbackSettings settings = player.Settings;
        foreach (var (key, value) in variant.Changes)
        {
            if (Knob.PlayerSetting(key) is { } apply)
            {
                settings = apply(settings, (float)value);
                continue;
            }
            JsonPath.Write(root, key, value);
        }
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(root.ToJsonString()));
        VehiclePackageDefinition package = VehicleConfigLoader.LoadPackage(stream);
        settings = settings with { GainRampSeconds = 0, NominalGain = (float)(JsonPath.Read(root, Knob.Weight) ?? settings.NominalGain) };
        settings.Validate();
        return new Built(package.Physics, package.Physics.ToVehicleSpecs(), package.Physics.Steering?.System, settings);
    }

    /// <summary>Écrit dans le fichier du jeu les valeurs du véhicule que l'essai change ; rend leur nombre. Les réglages du joueur n'en font pas partie.</summary>
    public int Save(Variant variant)
    {
        KeyValuePair<string, double>[] own = [.. variant.Changes.Where(c => Knob.PlayerSetting(c.Key) is null)];
        if (own.Length == 0) return 0;
        // Relu : le fichier a pu être modifié pendant la séance.
        (string text, _) = Load();
        foreach (var (path, value) in own) text = JsonPath.Edit(text, path, value);
        using (MemoryStream check = new(Encoding.UTF8.GetBytes(text))) VehicleConfigLoader.LoadPackage(check);
        bool bom = File.ReadAllBytes(FilePath) is [0xEF, 0xBB, 0xBF, ..];
        File.WriteAllText(FilePath, text, new UTF8Encoding(bom));
        (_text, _root) = Load();
        return own.Length;
    }

    /// <summary>Texte du fichier tel qu'il serait écrit, sans l'écrire.</summary>
    public string Preview(Variant variant) => variant.Changes.Where(c => Knob.PlayerSetting(c.Key) is null).Aggregate(_text, (t, c) => JsonPath.Edit(t, c.Key, c.Value));
}
