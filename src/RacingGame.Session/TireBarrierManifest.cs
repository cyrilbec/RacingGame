using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using RacingGame.Physics.Track;

namespace RacingGame.Session;

/// <summary>Atomic, fail-closed activation of the fixed families of the v1 sidecar.</summary>
internal static class TireBarrierManifest
{
    internal sealed record Result(StageSolid[] Obstacles, TireBarrierDefinition[] Barriers, string[] Diagnostics, MobileObjectDefinition[] Mobiles);

    /// <summary>Vrai si le profil de l'objet est de la famille <c>tireBarrier</c> (profil absent ou illisible : faux).</summary>
    static bool IsTireBarrier(JsonElement root, JsonElement entry) =>
        entry.TryGetProperty("profile", out JsonElement name) && name.ValueKind == JsonValueKind.String
        && root.TryGetProperty("profiles", out JsonElement profiles) && profiles.TryGetProperty(name.GetString()!, out JsonElement profile)
        && profile.TryGetProperty("family", out JsonElement family) && family.ValueKind == JsonValueKind.String && family.GetString() == "tireBarrier";

    /// <param name="includeTireBarriers">Faux : les objets de famille <c>tireBarrier</c> sont ignorés comme s'ils n'étaient pas dans le fichier.</param>
    public static Result Load(Func<string, Stream> open, StageSolid[] originals, bool includeTireBarriers = true)
    {
        JsonDocument document;
        try { using Stream stream = open("trackside_physics.json"); document = JsonDocument.Parse(stream); }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or KeyNotFoundException)
        { return new(originals, [], [], []); }
        catch (JsonException ex) { return new(originals, [], [$"trackside_physics.json: {ex.Message}"], []); }
        using (document)
        {
            List<string> diagnostics = [];
            Dictionary<string, JsonDocument> visualData = new(StringComparer.Ordinal); // une lecture par fichier visuel
            try
            {
                JsonElement root = document.RootElement;
                if (root.GetProperty("schemaVersion").GetInt32() != 1 || Text(root, "frame") != "ISO8855"
                    || !StagePackage.IsId(Text(root, "stage"))) throw new InvalidDataException("Version, repère ou circuit invalide.");
                JsonElement[] objects = root.GetProperty("objects").EnumerateArray()
                    .Where(o => includeTireBarriers || !IsTireBarrier(root, o)).ToArray();
                HashSet<string> duplicateIds = objects.GroupBy(o => Text(o, "id"), StringComparer.Ordinal)
                    .Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.Ordinal);
                HashSet<int> sharedObstacles = objects.SelectMany(o => Indices(o, "replaceObstacles").Concat(Indices(o, "retainObstacles")))
                    .GroupBy(i => i).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
                HashSet<string> sharedVisuals = SharedVisuals(objects);
                Dictionary<string, string?> hashes = new(StringComparer.Ordinal);                Dictionary<int, StageSolid[]> replacements = [];
                List<TireBarrierDefinition> barriers = [];
                List<MobileObjectDefinition> mobiles = [];
                foreach (JsonElement entry in objects.OrderBy(o => Text(o, "id"), StringComparer.Ordinal))
                {
                    string id = Text(entry, "id");
                    try
                    {
                        if (duplicateIds.Contains(id) || string.IsNullOrWhiteSpace(id)) throw new InvalidDataException("Identité absente ou partagée.");
                        if (sharedVisuals.Contains(id)) throw new InvalidDataException("Référence visuelle exclusive partagée.");
                        string family = Text(entry, "family");
                        if (family is not ("rigid" or "tireBarrier" or "mobile")) throw new InvalidDataException("Famille inconnue.");
                        int[] replace = Indices(entry, "replaceObstacles"), retain = Indices(entry, "retainObstacles");
                        if (replace.Concat(retain).Any(i => i < 0 || i >= originals.Length || sharedObstacles.Contains(i)))
                            throw new InvalidDataException("Référence de collision hors bornes ou partagée.");
                        JsonElement profile = root.GetProperty("profiles").GetProperty(Text(entry, "profile"));
                        if (Text(profile, "family") != family) throw new InvalidDataException("Famille du profil incompatible.");
                        Vector3 position = Vector(entry, "positionMeters"), normal = Vector(entry, "forward"), up = Vector(entry, "up");
                        Vector3 half = Vector(entry, "halfSizeMeters");
                        if (half.X <= 0 || half.Y <= 0 || half.Z <= 0) throw new InvalidDataException("Dimensions invalides.");
                        if (MathF.Abs(normal.LengthSquared() - 1) > .001f || MathF.Abs(up.LengthSquared() - 1) > .001f
                            || MathF.Abs(Vector3.Dot(normal, up)) > .001f) throw new InvalidDataException("Axes invalides.");
                        VerifySource("obstacles.json");
                        foreach (JsonElement visual in entry.GetProperty("visuals").EnumerateArray()) VerifyVisual(visual);
                        string[] visualBindings = entry.GetProperty("visuals").EnumerateArray()
                            .Select(v => $"{Text(v, "file")}#{Text(v, "mode")}#{v.GetRawText()}").ToArray();
                        if (family == "mobile")
                        {
                            foreach (int index in replace)
                                if (!FitsMobileBox(originals[index], position, normal, up, half))
                                    throw new InvalidDataException($"La boîte remplacée {index} ne correspond pas à la géométrie mobile.");
                            Vector3 inertia = VectorArray(profile.GetProperty("inertiaKgM2"));
                            MobilePieceDefinition[] pieces = profile.TryGetProperty("pieces", out JsonElement pieceArray)
                                ? pieceArray.EnumerateArray().Select(piece => new MobilePieceDefinition(Text(piece, "id"),
                                    VectorArray(piece.GetProperty("offsetMeters")), VectorArray(piece.GetProperty("halfSizeMeters")),
                                    Number(piece, "massKg"), BoxInertia(VectorArray(piece.GetProperty("halfSizeMeters")), Number(piece, "massKg")))).ToArray()
                                : [];
                            string visualOrigin = profile.TryGetProperty("visualOrigin", out _) ? Text(profile, "visualOrigin") : "center";
                            // Repère du corps : X avant, Y gauche, Z haut. « base » : origine du maillage au pied, sous le centre.
                            Vector3 originOffset = visualOrigin switch
                            {
                                "center" => Vector3.Zero,
                                "base" => new(0, 0, -half.Z),
                                _ => throw new InvalidDataException("visualOrigin inconnu : center ou base.")
                            };
                            mobiles.Add(new(id, position, normal, up, half, Number(profile, "massKg"), inertia,
                                Number(profile, "groundFriction"), Number(profile, "restitution"), Number(profile, "sleepSpeedMps"),
                                Number(profile, "sleepAngularRadPerSec"), Number(profile, "sleepSeconds"),
                                rollingResistance: Number(profile, "rollingResistance"),
                                breakForceNewtons: profile.TryGetProperty("breakForceN", out _) ? Number(profile, "breakForceN") : 0,
                                breakWindowSeconds: profile.TryGetProperty("forceWindowSeconds", out _) ? Number(profile, "forceWindowSeconds") : 0,
                                pieces: pieces, visualBindings: visualBindings, visualOriginOffsetMeters: originOffset));
                            foreach (int index in replace) replacements.Add(index, []);
                            continue;
                        }
                        if (family == "rigid")
                        {
                            if (replace.Length != 0 || Text(profile, "response") != "existing")
                                throw new InvalidDataException("Un rigide doit conserver sa réponse existante.");
                            continue;
                        }
                        float stroke = Number(entry, "strokeMeters");
                        if (stroke > 2 * half.X || Vector3.Distance(Vector(entry, "backstopFaceMeters"), position - normal * stroke) > .002f)
                            throw new InvalidDataException("Course ou butée incompatible avec la géométrie.");
                        JsonElement[] curve = profile.GetProperty("forceCurve").EnumerateArray().ToArray();
                        TireBarrierDefinition definition = new(id, position, normal, up, half.Y, half.Z, stroke,
                            curve.Select(p => p[0].GetSingle()).ToArray(), curve.Select(p => p[1].GetSingle()).ToArray(),
                            Number(profile, "compressionNsPerM"), Number(profile, "returnNsPerM"), Number(profile, "recoverySeconds"), visualBindings,
                            unloadEnergyFraction: profile.TryGetProperty("unloadEnergyFraction", out _) ? Number(profile, "unloadEnergyFraction") : 0)
                        {
                            VisualDepthMeters = 2 * half.X,
                            ClipCenterMeters = entry.TryGetProperty("clipCenterMeters", out _) ? Vector(entry, "clipCenterMeters") : position - half.X * normal,
                            ClipHalfSizeMeters = entry.TryGetProperty("clipHalfSizeMeters", out _) ? Vector(entry, "clipHalfSizeMeters") : half
                        };
                        // Prepare every replacement before committing any of this object's substitutions.
                        Dictionary<int, StageSolid[]> candidate = replace.ToDictionary(i => i, i => Split(originals[i], definition));
                        if (candidate.Count == 0) throw new InvalidDataException("Barrière sans collision d'origine vérifiée.");
                        foreach (var pair in candidate) replacements.Add(pair.Key, pair.Value);
                        barriers.Add(definition);
                    }
                    catch (Exception ex) when (InvalidEntry(ex)) { diagnostics.Add($"trackside_physics.json [{id}]: {ex.Message} Collision d'origine conservée."); }
                }
                List<StageSolid> obstacles = [];
                for (int i = 0; i < originals.Length; i++)
                    if (replacements.TryGetValue(i, out StageSolid[]? parts)) obstacles.AddRange(parts); else obstacles.Add(originals[i]);
                return new(obstacles.ToArray(), barriers.ToArray(), diagnostics.ToArray(), mobiles.ToArray());

                void VerifySource(string file)
                {
                    StagePackage.ValidateRelativePath(file);
                    string expected = root.GetProperty("sourcesSha256").GetProperty(file).GetString() ?? "";
                    if (!hashes.TryGetValue(file, out string? actual))
                    {
                        try { using Stream source = open(file); actual = Convert.ToHexStringLower(SHA256.HashData(source)); }
                        catch (Exception ex) when (ex is IOException or KeyNotFoundException) { actual = null; }
                        hashes.Add(file, actual);
                    }
                    if (actual != expected) throw new InvalidDataException($"Source absente ou périmée : {file}.");
                }

                void VerifyVisual(JsonElement visual)
                {
                    string file = Text(visual, "file"); VerifySource(file);
                    if (Text(visual, "mode") is not ("retain" or "replace" or "clip")) throw new InvalidDataException("Mode visuel invalide.");
                    if (!visualData.TryGetValue(file, out JsonDocument? data))
                    {
                        using Stream source = open(file);
                        data = file.EndsWith(".glb", StringComparison.Ordinal) ? ReadGlb(source) : JsonDocument.Parse(source);
                        visualData.Add(file, data);
                    }
                    int count;
                    string ranges;
                    if (file.EndsWith(".glb", StringComparison.Ordinal))
                    {
                        JsonElement glb = data.RootElement;
                        int node = visual.GetProperty("node").GetInt32(), mesh = visual.GetProperty("mesh").GetInt32();
                        if (glb.GetProperty("nodes")[node].GetProperty("mesh").GetInt32() != mesh) throw new InvalidDataException("Nœud/mesh incohérents.");
                        JsonElement primitive = glb.GetProperty("meshes")[mesh].GetProperty("primitives")[visual.GetProperty("primitive").GetInt32()];
                        count = glb.GetProperty("accessors")[primitive.GetProperty("indices").GetInt32()].GetProperty("count").GetInt32() / 3;
                        ranges = "triangles";
                    }
                    else { count = data.RootElement.GetProperty("instances").GetArrayLength(); ranges = "indices"; }
                    foreach (JsonElement range in visual.GetProperty(ranges).EnumerateArray())
                    {
                        int first = range[0].GetInt32(), length = range[1].GetInt32();
                        if (first < 0 || length <= 0 || first > count - length) throw new InvalidDataException("Référence visuelle hors bornes.");
                    }
                }
            }
            catch (Exception ex) when (InvalidEntry(ex))
            { return new(originals, [], [$"trackside_physics.json: {ex.Message} Collisions d'origine conservées."], []); }
            finally { foreach (JsonDocument cached in visualData.Values) cached.Dispose(); }
        }
    }

    private static bool InvalidEntry(Exception ex) => ex is InvalidDataException or JsonException or KeyNotFoundException
        or InvalidOperationException or ArgumentException or IndexOutOfRangeException or IOException or OverflowException or FormatException;
    private static string Text(JsonElement e, string name) => e.GetProperty(name).GetString() ?? "";
    private static float Number(JsonElement e, string name)
    {
        float value = e.GetProperty(name).GetSingle();
        return float.IsFinite(value) ? value : throw new InvalidDataException($"Nombre non fini : {name}.");
    }
    private static Vector3 Vector(JsonElement e, string name)
    { JsonElement v = e.GetProperty(name); return new(Number(v, "x"), Number(v, "y"), Number(v, "z")); }
    private static Vector3 VectorArray(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
    private static Vector3 BoxInertia(Vector3 half, float mass) => mass / 3f * new Vector3(
        half.Y * half.Y + half.Z * half.Z, half.X * half.X + half.Z * half.Z, half.X * half.X + half.Y * half.Y);

    private static bool FitsMobileBox(StageSolid solid, Vector3 position, Vector3 forward, Vector3 up, Vector3 half)
    {
        Vector3 side = Vector3.Normalize(Vector3.Cross(up, forward));
        Vector3[] mobileAxes = [forward, side, up];
        Vector3[] solidAxes = [solid.Right, solid.Up, solid.Front];
        Vector3 solidHalf = solid.HalfSize;
        float[] mobileSizes = [half.X, half.Y, half.Z];
        bool[] matched = new bool[3];
        for (int i = 0; i < 3; i++)
        {
            int best = -1; float alignment = .98f;
            for (int j = 0; j < 3; j++)
            {
                float candidate = MathF.Abs(Vector3.Dot(mobileAxes[i], solidAxes[j]));
                if (!matched[j] && candidate > alignment) { best = j; alignment = candidate; }
            }
            if (best < 0) return false;
            matched[best] = true;
            float sourceHalf = best switch { 0 => solidHalf.X, 1 => solidHalf.Y, _ => solidHalf.Z };
            if (sourceHalf > mobileSizes[i] + .02f) return false;
        }
        Vector3 offset = solid.Center - position;
        return MathF.Abs(Vector3.Dot(offset, forward)) <= half.X + .02f
            && MathF.Abs(Vector3.Dot(offset, side)) <= half.Y + .02f
            && MathF.Abs(Vector3.Dot(offset, up)) <= half.Z + .02f;
    }
    private static int[] Indices(JsonElement e, string name) => e.GetProperty(name).EnumerateArray().Select(i => i.GetInt32()).ToArray();

    private static HashSet<string> SharedVisuals(JsonElement[] objects)
    {
        List<(string Id, string Source, int First, int Count, bool Clip)> claims = [];
        HashSet<string> invalid = new(StringComparer.Ordinal);
        foreach (JsonElement entry in objects)
        foreach (JsonElement visual in entry.GetProperty("visuals").EnumerateArray())
        {
            string source = Text(visual, "file");
            string ranges = "indices";
            if (visual.TryGetProperty("triangles", out _))
            {
                ranges = "triangles";
                source += $"/{visual.GetProperty("node").GetInt32()}/{visual.GetProperty("mesh").GetInt32()}/{visual.GetProperty("primitive").GetInt32()}";
            }
            bool clip = Text(visual, "mode") == "clip";
            foreach (JsonElement range in visual.GetProperty(ranges).EnumerateArray())
            {
                string id = Text(entry, "id");
                int first = range[0].GetInt32(), count = range[1].GetInt32();
                claims.Add((id, source, first, count, clip));
            }
        }
        // Recouvrement de deux plages d'une même source (même résultat que la comparaison deux à deux, sans le coût quadratique).
        // Deux découpes (« clip ») peuvent partager des triangles : chaque client retranche ses boîtes l'une après l'autre.
        static bool Overlap((string Id, string Source, int First, int Count, bool Clip) a, (string Id, string Source, int First, int Count, bool Clip) b) =>
            !(a.Clip && b.Clip) && (long)a.First < (long)b.First + b.Count && (long)b.First < (long)a.First + a.Count;
        foreach (var group in claims.GroupBy(c => c.Source, StringComparer.Ordinal))
        {
            var all = group.ToList();
            var odd = all.Where(c => c.Count <= 0).ToList(); // plages vides ou négatives : comparaison exhaustive
            foreach (var claim in odd)
                foreach (var other in all)
                    if (Overlap(claim, other)) { invalid.Add(claim.Id); invalid.Add(other.Id); }
            var sorted = all.Where(c => c.Count > 0).OrderBy(c => c.First).ToList();
            List<(string Id, string Source, int First, int Count, bool Clip)> active = [];
            foreach (var claim in sorted)
            {
                active.RemoveAll(a => (long)a.First + a.Count <= claim.First);
                foreach (var other in active)
                    if (!(claim.Clip && other.Clip)) { invalid.Add(claim.Id); invalid.Add(other.Id); }
                active.Add(claim);
            }
        }
        return invalid;
    }

    private static JsonDocument ReadGlb(Stream stream)
    {
        using BinaryReader reader = new(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        if (reader.ReadUInt32() != 0x46546c67 || reader.ReadUInt32() != 2) throw new InvalidDataException("GLB invalide.");
        _ = reader.ReadUInt32();
        uint length = reader.ReadUInt32();
        if (length > 64 * 1024 * 1024 || reader.ReadUInt32() != 0x4e4f534a) throw new InvalidDataException("Chunk JSON GLB invalide.");
        return JsonDocument.Parse(reader.ReadBytes(checked((int)length)));
    }

    private static StageSolid[] Split(StageSolid box, TireBarrierDefinition b)
    {
        // Only a geometrically aligned original may be substituted. Preserve both vertical remainders.
        if (MathF.Abs(Vector3.Dot(box.Right, b.Normal)) < .9999f || MathF.Abs(Vector3.Dot(box.Up, b.Up)) < .9999f
            || MathF.Abs(Vector3.Dot(box.Front, b.Tangent)) < .9999f
            || MathF.Abs(box.HalfSize.Z - b.HalfWidthMeters) > .003f
            || MathF.Abs(Vector3.Dot(box.Center - b.FaceMeters, b.Tangent)) > .003f)
            throw new InvalidDataException("Substitution non alignée ou longueur différente de la collision source.");
        float middle = Vector3.Dot(b.FaceMeters - box.Center, box.Up);
        float normalCenter = Vector3.Dot(box.Center - b.FaceMeters, b.Normal);
        if (normalCenter + box.HalfSize.X > .003f || normalCenter - box.HalfSize.X < -b.StrokeMeters)
            throw new InvalidDataException("La collision source n'est pas contenue dans la couche avant la butée.");
        float low = middle - b.HalfHeightMeters, high = middle + b.HalfHeightMeters;
        if (low < -box.HalfSize.Y || high > box.HalfSize.Y) throw new InvalidDataException("Hauteur hors collision source.");
        List<StageSolid> result = [];
        if (low > -box.HalfSize.Y) result.Add(box with { Center = box.Center + box.Up * ((low - box.HalfSize.Y) / 2), HalfSize = box.HalfSize with { Y = (low + box.HalfSize.Y) / 2 } });
        if (high < box.HalfSize.Y) result.Add(box with { Center = box.Center + box.Up * ((high + box.HalfSize.Y) / 2), HalfSize = box.HalfSize with { Y = (box.HalfSize.Y - high) / 2 } });
        result.Add(new(b.FaceMeters - b.Normal * (b.StrokeMeters + box.HalfSize.X), b.Normal, b.Up, b.Tangent,
            new(box.HalfSize.X, b.HalfHeightMeters, b.HalfWidthMeters)));
        return result.ToArray();
    }
}
