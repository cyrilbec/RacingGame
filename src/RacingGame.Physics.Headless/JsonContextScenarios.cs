using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Surfaces;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>
/// json : configuration. Empreinte canonique de ce que lisent les chargeurs JSON (véhicules, catalogue de surfaces, spéciales) :
/// elle doit rester identique avant et après le passage du JSON par réflexion au JSON généré.
/// </summary>
internal static class JsonContextScenarios
{
    // Empreintes SHA-256 mesurées avec le JSON par réflexion (commit précédant la bascule), jamais modifiées ensuite ; les trois empreintes « vehicle » ont été recalées après la fusion avec main, puis regénérées (décision utilisateur, 2026-12-03) : elles dépendent des dossiers audio/ et props/ locaux, ignorés par git. Les quatre empreintes « vehicle » ont été recalées après l'audit du moteur physique (sphères de passage de roue, constantes de transmission et d'assistance lues du manifeste). Les trois empreintes « stage » ont été recalées au plan 47 (champ tirePatchFollowsSlope de StagePackage) ; les clés « vehicle » et « surfaces » sont inchangées.
    // Clé : « vehicle:<dossier> », « surfaces », « stage:<dossier> ». Une clé absente fait échouer le scénario en affichant l'empreinte observée.
    private static readonly Dictionary<string, string> Expected = new(StringComparer.Ordinal)
    {
        ["vehicle:2024_porsche_992_gt3_r"] = "91D0EBB8CA5B750276AACD2C704ABBA0F7EA1FA68707F6FC148105A79F4F9535",
        ["vehicle:mercedes_amg_gt3"] = "5C8E854BD5EB69E969E0C0531EFE2382E67B9737B2FF1D9857F07F7216729681",
        ["vehicle:porsche_992_gt3_cup"] = "A80E8537522197564FCD0143F47261F12A052A052DED41DB22B7CE1BB0F936D2",
        ["vehicle:indycar_2026_road"] = "FBB15E26508EDC2D62F6A2502D005D67A1893E07D19625E38E03BEBBBF1C6B39",
        ["surfaces"] = "7C6A8CACC2CA08E2AD46D98592D1844CB3BCED6465F29545F0FBABAB6B0EE015",
        ["stage:sebring"] = "92A925B8F6024AFD5CEC8385818ED581BB7ACE3BE3C44A9806E840D26814E084",
        ["stage:daytona"] = "00E6FD290823AF2696A9EE7193A2B656BBDCE7C3FC68F85BEBACFCC5D427110A",
        ["stage:long_beach"] = "CE7D257CD51F21B354A398860D9E457617791920BFDCCDB4C37DCB2E99C766AD",
        ["stage:road_atlanta"] = "6AB4AC4A81CFF3FA645EEB4E4308F9BB0A63E09C03DFF9BFAEAE577E1560B927",
    };

    public static void Verify(string packagesDirectory, string stagesDirectory)
    {
        Dictionary<string, string> observed = new(StringComparer.Ordinal);

        foreach (string folder in Directory.GetDirectories(packagesDirectory).OrderBy(path => path, StringComparer.Ordinal))
        {
            string manifest = Path.Combine(folder, "vehicle.json");
            if (!File.Exists(manifest)) continue;
            observed["vehicle:" + Path.GetFileName(folder)] = Fingerprint(VehicleConfigLoader.LoadPackage(manifest));
        }

        string surfaces = Path.Combine(packagesDirectory, "..", "surfaces", "surfaces.json");
        if (!File.Exists(surfaces)) surfaces = Path.Combine(AppContext.BaseDirectory, "surfaces", "surfaces.json");
        SurfaceCatalog catalog = SurfaceCatalog.Load(surfaces);
        StringBuilder surfaceText = new();
        foreach (SurfaceType type in Enum.GetValues<SurfaceType>())
        {
            surfaceText.Append(type).Append('=');
            Describe(catalog.Get(type), surfaceText, 0);
            surfaceText.Append(';');
        }
        Describe(catalog.Curb, surfaceText, 0);
        surfaceText.Append(';');
        Describe(catalog.Contamination, surfaceText, 0);
        observed["surfaces"] = Hash(surfaceText.ToString());

        if (Directory.Exists(stagesDirectory))
            foreach (string folder in Directory.GetDirectories(stagesDirectory).OrderBy(path => path, StringComparer.Ordinal))
            {
                if (!File.Exists(Path.Combine(folder, "stage.json"))) continue;
                observed["stage:" + Path.GetFileName(folder)] =
                    Fingerprint(StagePackage.Read(path => File.OpenRead(Path.Combine(folder, path))));
            }

        if (observed.Count < 4) throw new Exception($"json : trop peu de configurations lues ({observed.Count})");
        List<string> failures = [];
        foreach ((string key, string hash) in observed)
        {
            if (!Expected.TryGetValue(key, out string? expected)) failures.Add($"{key} : empreinte non inscrite, observée {hash}");
            else if (expected != hash) failures.Add($"{key} : attendue {expected}, observée {hash}");
        }
        foreach (string key in Expected.Keys.Where(key => !observed.ContainsKey(key)))
            failures.Add($"{key} : configuration inscrite mais absente");
        if (failures.Count > 0) throw new Exception("json : empreintes différentes. " + string.Join(" | ", failures));
    }

    private static IEnumerable<DictionaryEntry> Entries(IDictionary dictionary)
    {
        IDictionaryEnumerator enumerator = dictionary.GetEnumerator();
        while (enumerator.MoveNext()) yield return enumerator.Entry;
    }

    private static string Fingerprint(object value)
    {
        StringBuilder text = new();
        Describe(value, text, 0);
        return Hash(text.ToString());
    }

    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    /// <summary>Parcours canonique : propriétés et champs publics d'instance triés par nom, récursif, nombres en « R » invariant.</summary>
    private static void Describe(object? value, StringBuilder text, int depth)
    {
        switch (value)
        {
            case null: text.Append("null"); return;
            case string s: text.Append('"').Append(s).Append('"'); return;
            case bool b: text.Append(b ? "true" : "false"); return;
            case char c: text.Append('\'').Append(c).Append('\''); return;
            case float f: text.Append(f.ToString("R", CultureInfo.InvariantCulture)).Append('f'); return;
            case double d: text.Append(d.ToString("R", CultureInfo.InvariantCulture)).Append('d'); return;
            case decimal m: text.Append(m.ToString(CultureInfo.InvariantCulture)); return;
            case Enum e: text.Append(e.GetType().Name).Append('.').Append(e); return;
            case JsonElement element: text.Append(element.GetRawText()); return;
            case IFormattable formattable when value.GetType().IsPrimitive:
                text.Append(formattable.ToString(null, CultureInfo.InvariantCulture)); return;
        }
        if (depth > 16) { text.Append("<profondeur>"); return; }

        if (value is IDictionary dictionary)
        {
            text.Append('{');
            foreach (DictionaryEntry entry in Entries(dictionary)
                         .OrderBy(entry => Convert.ToString(entry.Key, CultureInfo.InvariantCulture), StringComparer.Ordinal))
            {
                text.Append(Convert.ToString(entry.Key, CultureInfo.InvariantCulture)).Append(':');
                Describe(entry.Value, text, depth + 1);
                text.Append(',');
            }
            text.Append('}');
            return;
        }
        if (value is IEnumerable sequence)
        {
            text.Append('[');
            foreach (object? item in sequence) { Describe(item, text, depth + 1); text.Append(','); }
            text.Append(']');
            return;
        }

        Type type = value.GetType();
        text.Append(type.Name).Append('{');
        foreach (MemberInfo member in type.GetMembers(BindingFlags.Public | BindingFlags.Instance)
                     .Where(member => member is FieldInfo || member is PropertyInfo { CanRead: true } property && property.GetIndexParameters().Length == 0)
                     .OrderBy(member => member.Name, StringComparer.Ordinal))
        {
            text.Append(member.Name).Append('=');
            object? child;
            try { child = member is FieldInfo field ? field.GetValue(value) : ((PropertyInfo)member).GetValue(value); }
            catch (TargetInvocationException) { text.Append("<erreur>;"); continue; }
            Describe(child, text, depth + 1);
            text.Append(';');
        }
        text.Append('}');
    }
}
