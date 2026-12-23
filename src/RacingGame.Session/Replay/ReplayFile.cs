using System.Buffers.Binary;
using System.IO.Compression;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Session.Replay;

/// <summary>
/// Un replay : en-tête, état initial et une commande par pas du solveur (le pas <c>n</c> est <c>Commands[n - 1]</c>).
/// Format binaire versionné décrit dans <c>docs/replay.md</c> : conteneur <c>RGRP</c>, charge utile compressée en Brotli,
/// commandes sans perte codées par plages puis par plans d'octets.
/// </summary>
public sealed class ReplayFile
{
    public const int CurrentFormatVersion = 9;
    /// <summary>Plus ancienne version encore lue : la 3, sans signature du mode de calcul (lue <c>legacy</c>).</summary>
    public const int OldestReadableFormatVersion = 3;
    /// <summary>Nombre maximal de pas accepté (plus d'une heure à 1 000 Hz), pour borner la mémoire d'une lecture.</summary>
    public const int MaxSteps = 5_000_000;

    private const int ContainerHeaderBytes = 48;
    private const int MaxPayloadBytes = 256 * 1024 * 1024;
    private const int MaxStringBytes = 4096;
    private const int MaxParameters = 256;
    private const int MaxPhysicsHz = 100_000;
    private static readonly byte[] Magic = "RGRP"u8.ToArray();
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    private readonly DriverInputs[] _commands;

    /// <summary>Prend possession de <paramref name="commands"/> sans la copier : ne plus la modifier ensuite.</summary>
    public ReplayFile(ReplayHeader header, VehicleSpawn spawn, DriverInputs[] commands, RubberGrid? rubberStart = null, float rubberLevel = 0f)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(commands);
        if (commands.Length > MaxSteps)
            throw new ArgumentException($"Un replay ne peut pas dépasser {MaxSteps} pas ({commands.Length} fournis).", nameof(commands));
        if (rubberStart is not null)
        {
            SortedDictionary<string, string> parameters = new(StringComparer.Ordinal);
            foreach (var parameter in header.DriverParameters) parameters.Add(parameter.Key, parameter.Value);
            parameters["rubber.level"] = rubberLevel.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            parameters["rubber.sha256"] = Convert.ToHexString(rubberStart.ContentHash()).ToLowerInvariant();
            header = header with { DriverParameters = parameters };
            RubberStart = rubberStart.Clone();
        }
        ValidateHeader(header, (message) => new ArgumentException(message, nameof(header)));
        Header = header;
        Spawn = spawn;
        _commands = commands;
    }

    public ReplayHeader Header { get; private set; }
    public RubberGrid? RubberStart { get; private set; }

    /// <summary>
    /// Pose la grille de gomme du départ d'un replay lu d'un flux (le fichier ne la porte pas : seule sa somme de contrôle est dans l'en-tête). Le serveur de réseau
    /// la reconstruit de ses propres données avant de re-simuler le tour d'un client.
    /// </summary>
    public void UseRubberStart(RubberGrid grid)
    {
        ArgumentNullException.ThrowIfNull(grid);
        RubberStart = grid.Clone();
    }

    /// <summary>Participants, states, contacts of the player and track effects of a race against other cars (format 7); null for versions 3 to 6 and for a solo race.</summary>
    public HybridReplayData? Hybrid { get; set; }
    public VehicleSpawn Spawn { get; }
    public IReadOnlyList<DriverInputs> Commands => _commands;
    public int StepCount => _commands.Length;
    public double DurationSeconds => _commands.Length / (double)Header.PhysicsHz;

    public void Save(string path)
    {
        if (RubberStart is { } rubber)
        {
            SortedDictionary<string, string> parameters = new(StringComparer.Ordinal);
            foreach (var parameter in Header.DriverParameters) parameters.Add(parameter.Key, parameter.Value);
            parameters["rubber.sha256"] = Convert.ToHexString(rubber.ContentHash()).ToLowerInvariant();
            Header = Header with { DriverParameters = parameters };
            using FileStream annex = new(path + ".rubber.bin", FileMode.Create, FileAccess.Write, FileShare.None);
            rubber.Write(annex);
        }
        else if (Header.DriverParameters.ContainsKey("rubber.sha256"))
            throw new InvalidDataException("La grille de gomme du rejeu est absente.");
        using FileStream stream = new(path, FileMode.Create, FileAccess.Write, FileShare.None);
        Write(stream);
    }

    public static ReplayFile Load(string path)
    {
        using FileStream stream = File.OpenRead(path);
        ReplayFile file = Read(stream);
        if (file.Header.DriverParameters.TryGetValue("rubber.sha256", out string? expected))
        {
            try
            {
                using FileStream annex = File.OpenRead(path + ".rubber.bin");
                RubberGrid rubber = RubberGrid.Read(annex);
                annex.Position = 0;
                if (!string.Equals(Convert.ToHexString(SHA256.HashData(annex)), expected, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("L'empreinte de la grille de gomme du rejeu ne correspond pas.");
                file.RubberStart = rubber;
            }
            catch (IOException ex) { throw new InvalidDataException("La grille de gomme du rejeu est absente ou invalide.", ex); }
        }
        return file;
    }

    public void Write(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        byte[] payload = BuildPayload();
        byte[] compressed;
        using (MemoryStream packed = new())
        {
            using (BrotliStream brotli = new(packed, CompressionLevel.Optimal, leaveOpen: true))
                brotli.Write(payload);
            compressed = packed.ToArray();
        }
        byte[] head = new byte[ContainerHeaderBytes];
        Magic.CopyTo(head, 0);
        BinaryPrimitives.WriteUInt16LittleEndian(head.AsSpan(4), CurrentFormatVersion);
        BinaryPrimitives.WriteUInt16LittleEndian(head.AsSpan(6), 1); // 1 = Brotli
        BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(8), (uint)payload.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(12), (uint)compressed.Length);
        SHA256.HashData(payload).CopyTo(head.AsSpan(16));
        stream.Write(head);
        stream.Write(compressed);
    }

    /// <exception cref="InvalidDataException">Fichier tronqué, de signature ou de version inconnue, altéré ou incohérent.</exception>
    public static ReplayFile Read(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        byte[] head = new byte[ContainerHeaderBytes];
        int got = stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
        if (got < Magic.Length) throw Truncated("l'en-tête du conteneur");
        if (!head.AsSpan(0, Magic.Length).SequenceEqual(Magic))
            throw new InvalidDataException("Ce fichier n'est pas un replay RacingGame : la signature « RGRP » est absente.");
        if (got < head.Length) throw Truncated("l'en-tête du conteneur");

        int version = BinaryPrimitives.ReadUInt16LittleEndian(head.AsSpan(4));
        if (version is 1 or 2)
            throw new InvalidDataException($"Replay de version {version} : ce format n'est plus lu (la version 3 ajoute le mode de dégâts). Régénérez le replay avec cette version de RacingGame.");
        if (version < OldestReadableFormatVersion || version > CurrentFormatVersion)
            throw new InvalidDataException($"Version de format {version} non prise en charge (cette version de RacingGame lit les versions {OldestReadableFormatVersion} et {CurrentFormatVersion}).");
        int compression = BinaryPrimitives.ReadUInt16LittleEndian(head.AsSpan(6));
        if (compression != 1)
            throw new InvalidDataException($"Méthode de compression {compression} inconnue (seule la valeur 1, Brotli, est définie).");
        uint payloadLength = BinaryPrimitives.ReadUInt32LittleEndian(head.AsSpan(8));
        uint compressedLength = BinaryPrimitives.ReadUInt32LittleEndian(head.AsSpan(12));
        if (payloadLength == 0 || payloadLength > MaxPayloadBytes)
            throw new InvalidDataException($"Taille de contenu incohérente ({payloadLength} octets ; maximum {MaxPayloadBytes}).");
        if (compressedLength == 0 || compressedLength > MaxPayloadBytes + 1024 * 1024)
            throw new InvalidDataException($"Taille compressée incohérente ({compressedLength} octets).");

        byte[] compressed = new byte[compressedLength];
        if (stream.ReadAtLeast(compressed, compressed.Length, throwOnEndOfStream: false) < compressed.Length)
            throw Truncated("les données compressées");
        if (stream.ReadByte() != -1)
            throw new InvalidDataException("Le fichier contient des octets en trop après les données compressées.");

        byte[] payload = Decompress(compressed, (int)payloadLength);
        if (!SHA256.HashData(payload).AsSpan().SequenceEqual(head.AsSpan(16, 32)))
            throw new InvalidDataException("Le contenu du replay est altéré : la somme de contrôle SHA-256 ne correspond pas.");
        return Parse(payload, version);
    }

    private static byte[] Decompress(byte[] compressed, int expected)
    {
        try
        {
            using MemoryStream source = new(compressed);
            using BrotliStream brotli = new(source, CompressionMode.Decompress);
            byte[] payload = new byte[expected];
            if (brotli.ReadAtLeast(payload, expected, throwOnEndOfStream: false) < expected)
                throw Truncated("le contenu décompressé");
            if (brotli.ReadByte() != -1)
                throw new InvalidDataException("Le contenu décompressé est plus long que la taille annoncée.");
            return payload;
        }
        catch (InvalidDataException) { throw; }
        catch (Exception ex) when (ex is IOException or InvalidOperationException)
        {
            throw new InvalidDataException("Les données compressées du replay sont corrompues.", ex);
        }
    }

    // ---- Écriture de la charge utile ----

    private byte[] BuildPayload()
    {
        using MemoryStream stream = new();
        using BinaryWriter w = new(stream, Encoding.UTF8, leaveOpen: true);
        ReplayHeader h = Header;
        w.Write(h.VehicleId);
        w.Write(h.StageId);
        w.Write(h.VehicleConfigSha256);
        w.Write(h.StageConfigSha256);
        w.Write(h.SolverVersion);
        w.Write(h.PhysicsModelSignature);
        w.Write(h.LiveryId);
        w.Write(h.PhysicsHz);
        w.Write((byte)h.Origin);
        w.Write((byte)h.Damage);
        w.Write(h.DriverParameters.Count);
        foreach ((string key, string value) in h.DriverParameters.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            w.Write(key);
            w.Write(value);
        }
        w.Write(h.Integrity.HasValue);
        if (h.Integrity is { } integrity)
        {
            w.Write(integrity.ElapsedSeconds);
            w.Write(integrity.CheckpointsPassed);
            WriteVector(w, integrity.FinalPosition);
            WriteQuaternion(w, integrity.FinalOrientation);
        }
        WriteVector(w, Spawn.PositionMeters);
        WriteQuaternion(w, Spawn.Orientation);
        w.Write(Spawn.InitialGear);
        WriteCommands(w);
        HybridReplayCodec.Write(w, Hybrid, h.PhysicsHz);
        w.Flush();
        return stream.ToArray();
    }

    private void WriteCommands(BinaryWriter w)
    {
        const int words = ReplayCommand.WordCount;
        int n = _commands.Length;
        List<int> lengths = [];
        List<int> flags = [];
        List<uint> values = [];
        Span<uint> current = stackalloc uint[words];
        uint[] previous = new uint[words];
        int previousFlags = 0;
        for (int i = 0; i < n; i++)
        {
            int f = ReplayCommand.Pack(in _commands[i], current);
            if (i > 0 && f == previousFlags && current.SequenceEqual(previous))
            {
                lengths[^1]++;
                continue;
            }
            lengths.Add(1);
            flags.Add(f);
            foreach (uint word in current) values.Add(word);
            current.CopyTo(previous);
            previousFlags = f;
        }

        int runs = lengths.Count;
        w.Write(n);
        w.Write(runs);
        foreach (int length in lengths) w.Write7BitEncodedInt(length);
        // Plans d'octets de l'écart (XOR) avec la plage précédente : un signal lisse laisse les octets de poids fort à zéro.
        for (int plane = 0; plane < ReplayCommand.FlagPlanes; plane++)
            for (int r = 0; r < runs; r++)
                w.Write((byte)((flags[r] ^ (r > 0 ? flags[r - 1] : 0)) >> (8 * plane)));
        for (int word = 0; word < words; word++)
            for (int plane = 0; plane < 4; plane++)
                for (int r = 0; r < runs; r++)
                {
                    uint delta = values[r * words + word] ^ (r > 0 ? values[(r - 1) * words + word] : 0u);
                    w.Write((byte)(delta >> (8 * plane)));
                }
    }

    private static void WriteVector(BinaryWriter w, Vector3 v) { w.Write(v.X); w.Write(v.Y); w.Write(v.Z); }
    private static void WriteQuaternion(BinaryWriter w, Quaternion q) { w.Write(q.X); w.Write(q.Y); w.Write(q.Z); w.Write(q.W); }

    // ---- Lecture de la charge utile ----

    private static ReplayFile Parse(byte[] payload, int version)
    {
        PayloadReader r = new(payload);
        string vehicleId = r.String(), stageId = r.String(), vehicleSha = r.String(), stageSha = r.String(), solver = r.String();
        // Version 3 : pas de signature du mode de calcul, lue « legacy » (l'historique).
        string modelSignature = version >= 4 ? r.String() : PhysicsModelSignature.Legacy;
        // Versions 3 à 5 : pas de livrée enregistrée, lue vide (livrée par défaut, la seule qui existait).
        string liveryId = version >= 6 ? r.String() : "";
        int hz = r.Int32();
        byte originByte = r.Byte();
        if (!Enum.IsDefined((ReplayOrigin)originByte))
            throw Inconsistent($"origine {originByte} inconnue");
        byte damageByte = r.Byte();
        if (!Enum.IsDefined((DamageMode)damageByte))
            throw Inconsistent($"mode de dégâts {damageByte} inconnu");
        int parameterCount = r.Int32();
        if (parameterCount is < 0 or > MaxParameters)
            throw Inconsistent($"nombre de paramètres du pilote hors bornes ({parameterCount})");
        Dictionary<string, string> parameters = new(parameterCount, StringComparer.Ordinal);
        for (int i = 0; i < parameterCount; i++)
            if (!parameters.TryAdd(r.String(), r.String()))
                throw Inconsistent("paramètre du pilote en double");
        ReplayIntegrity? integrity = null;
        byte hasIntegrity = r.Byte();
        if (hasIntegrity > 1) throw Inconsistent("indicateur d'intégrité invalide");
        if (hasIntegrity == 1)
        {
            double elapsed = r.Double();
            int checkpoints = r.Int32();
            Vector3 position = r.Vec3();
            Quaternion orientation = r.Quat();
            if (!double.IsFinite(elapsed) || elapsed < 0 || checkpoints < 0 || !IsFinite(position) || !IsFinite(orientation))
                throw Inconsistent("résultat d'intégrité non fini ou négatif");
            integrity = new ReplayIntegrity(elapsed, checkpoints, position, orientation);
        }
        Vector3 spawnPosition = r.Vec3();
        Quaternion spawnOrientation = r.Quat();
        int spawnGear = r.Int32();
        if (!IsFinite(spawnPosition) || !IsFinite(spawnOrientation))
            throw Inconsistent("pose initiale non finie");

        ReplayHeader header = new()
        {
            FormatVersion = version, VehicleId = vehicleId, StageId = stageId,
            VehicleConfigSha256 = vehicleSha, StageConfigSha256 = stageSha, SolverVersion = solver, PhysicsModelSignature = modelSignature, LiveryId = liveryId, PhysicsHz = hz,
            Origin = (ReplayOrigin)originByte, Damage = (DamageMode)damageByte, DriverParameters = parameters, Integrity = integrity
        };
        ValidateHeader(header, message => new InvalidDataException("Replay incohérent : " + message + "."));
        DriverInputs[] commands = ReadCommands(ref r, version);
        HybridReplayData? hybrid = null;
        if (version >= 7)
        {
            ReadOnlySpan<byte> participants = r.Take(r.Int7Bit());
            ReadOnlySpan<byte> states = r.Take(r.Int7Bit());
            ReadOnlySpan<byte> contacts = r.Take(r.Int7Bit());
            ReadOnlySpan<byte> effects = r.Take(r.Int7Bit());
            // Le sillage du joueur est la cinquième section, présente dès qu'une des quatre autres l'est (une course seule n'en a que quatre, vides).
            bool hybridRace = !participants.IsEmpty || !states.IsEmpty || !contacts.IsEmpty || !effects.IsEmpty;
            ReadOnlySpan<byte> wakes = hybridRace ? r.Take(r.Int7Bit()) : default;
            // Format 8 : la section des corrections du joueur (bascules du rollback) suit toujours.
            ReadOnlySpan<byte> corrections = version >= 8 ? r.Take(r.Int7Bit()) : default;
            // Format 9 : les objets mobiles et les barrières de pneus sur lesquels les autres voitures ont agi, toujours présents eux aussi.
            ReadOnlySpan<byte> mobiles = version >= 9 ? r.Take(r.Int7Bit()) : default;
            ReadOnlySpan<byte> barriers = version >= 9 ? r.Take(r.Int7Bit()) : default;
            hybrid = HybridReplayCodec.Read(participants, states, contacts, effects, wakes, corrections, mobiles, barriers, hz);
        }
        if (!r.AtEnd) throw Inconsistent("octets en trop après les commandes");
        return new ReplayFile(header, new VehicleSpawn(spawnPosition, spawnOrientation, spawnGear), commands) { Hybrid = hybrid };
    }

    private static DriverInputs[] ReadCommands(ref PayloadReader r, int version)
    {
        // Versions 3 et 4 : onze mots ; le mot de la palette hybride (plan 112) se lit à zéro, les drapeaux push-to-pass et hybride à faux.
        int words = version >= 5 ? ReplayCommand.WordCount : ReplayCommand.LegacyWordCount;
        int steps = r.Int32(), runs = r.Int32();
        if (steps is < 0 or > MaxSteps) throw Inconsistent($"nombre de pas hors bornes ({steps} ; maximum {MaxSteps})");
        if (runs < 0 || runs > steps || (steps > 0 && runs == 0))
            throw Inconsistent($"{runs} plages pour {steps} pas");
        // Chaque plage coûte au moins un octet de longueur, trois de drapeaux et 4 plans pour chacun des onze mots.
        if ((long)runs * (1 + ReplayCommand.FlagPlanes + 4 * words) > r.Remaining) throw Truncated("les commandes");

        int[] lengths = new int[runs];
        long total = 0;
        for (int i = 0; i < runs; i++)
        {
            int length = r.Int7Bit();
            if (length < 1) throw Inconsistent($"la plage {i} a une longueur nulle");
            total += length;
            if (total > steps) throw Inconsistent($"les longueurs de plages dépassent les {steps} pas annoncés");
            lengths[i] = length;
        }
        if (total != steps) throw Inconsistent($"les plages couvrent {total} pas au lieu des {steps} annoncés");

        int[] flags = new int[runs];
        for (int plane = 0; plane < ReplayCommand.FlagPlanes; plane++)
        {
            ReadOnlySpan<byte> bytes = r.Take(runs);
            for (int i = 0; i < runs; i++) flags[i] |= bytes[i] << (8 * plane);
        }
        for (int i = 0; i < runs; i++)
        {
            if (i > 0) flags[i] ^= flags[i - 1];
            if ((flags[i] & ~ReplayCommand.KnownFlags) != 0) throw Inconsistent($"drapeaux inconnus à la plage {i}");
        }
        uint[] values = new uint[runs * words];
        for (int word = 0; word < words; word++)
            for (int plane = 0; plane < 4; plane++)
            {
                ReadOnlySpan<byte> bytes = r.Take(runs);
                for (int i = 0; i < runs; i++) values[i * words + word] |= (uint)bytes[i] << (8 * plane);
            }
        for (int i = 1; i < runs; i++)
            for (int word = 0; word < words; word++)
                values[i * words + word] ^= values[(i - 1) * words + word];

        DriverInputs[] commands = new DriverInputs[steps];
        int step = 0;
        Span<uint> full = stackalloc uint[ReplayCommand.WordCount];
        for (int i = 0; i < runs; i++)
        {
            full.Clear();
            values.AsSpan(i * words, words).CopyTo(full);
            DriverInputs command = ReplayCommand.Unpack(flags[i], full);
            Array.Fill(commands, command, step, lengths[i]);
            step += lengths[i];
        }
        return commands;
    }

    private static void ValidateHeader(ReplayHeader h, Func<string, Exception> fail)
    {
        if (h.VehicleId is null || h.StageId is null || h.SolverVersion is null || h.VehicleConfigSha256 is null ||
            h.StageConfigSha256 is null || h.DriverParameters is null || h.PhysicsModelSignature is null || h.LiveryId is null)
            throw fail("une chaîne de l'en-tête est absente");
        if (h.VehicleId.Length == 0) throw fail("identifiant de véhicule vide");
        if (h.StageId.Length == 0) throw fail("identifiant de circuit vide");
        if (h.PhysicsModelSignature.Length == 0) throw fail("signature du mode de calcul vide");
        if (h.PhysicsHz is < 1 or > MaxPhysicsHz) throw fail($"fréquence de physique hors bornes ({h.PhysicsHz} Hz)");
        if (h.VehicleConfigSha256.Length != 0 && !ReplayHash.IsHex64(h.VehicleConfigSha256))
            throw fail("empreinte du véhicule invalide (64 caractères hexadécimaux minuscules attendus)");
        if (h.StageConfigSha256.Length != 0 && !ReplayHash.IsHex64(h.StageConfigSha256))
            throw fail("empreinte du circuit invalide (64 caractères hexadécimaux minuscules attendus)");
        if (!Enum.IsDefined(h.Origin)) throw fail("origine inconnue");
        if (!Enum.IsDefined(h.Damage)) throw fail("mode de dégâts inconnu");
        if (h.DriverParameters.Count > MaxParameters) throw fail($"plus de {MaxParameters} paramètres du pilote");
        foreach ((string key, string value) in h.DriverParameters)
            if (key is null || value is null || StrictUtf8.GetByteCount(key) > MaxStringBytes || StrictUtf8.GetByteCount(value) > MaxStringBytes)
                throw fail("paramètre du pilote trop long ou absent");
        foreach (string text in new[] { h.VehicleId, h.StageId, h.SolverVersion, h.PhysicsModelSignature, h.LiveryId })
            if (StrictUtf8.GetByteCount(text) > MaxStringBytes) throw fail($"chaîne de plus de {MaxStringBytes} octets");
    }

    private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
    private static bool IsFinite(Quaternion q) => float.IsFinite(q.X) && float.IsFinite(q.Y) && float.IsFinite(q.Z) && float.IsFinite(q.W);

    private static InvalidDataException Truncated(string what) =>
        new($"Le fichier de replay est tronqué : {what} est incomplet.");

    private static InvalidDataException Inconsistent(string what) => new($"Replay incohérent : {what}.");

    /// <summary>Lecteur borné de la charge utile : tout dépassement est un fichier tronqué.</summary>
    private ref struct PayloadReader(byte[] data)
    {
        private readonly byte[] _data = data;
        private int _position;

        public readonly int Remaining => _data.Length - _position;
        public readonly bool AtEnd => _position == _data.Length;

        public ReadOnlySpan<byte> Take(int count)
        {
            if (count < 0 || count > Remaining) throw Truncated("la charge utile");
            ReadOnlySpan<byte> bytes = _data.AsSpan(_position, count);
            _position += count;
            return bytes;
        }

        public byte Byte() => Take(1)[0];
        public int Int32() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));
        public float Single() => BinaryPrimitives.ReadSingleLittleEndian(Take(4));
        public double Double() => BinaryPrimitives.ReadDoubleLittleEndian(Take(8));
        public Vector3 Vec3() => new(Single(), Single(), Single());
        public Quaternion Quat() => new(Single(), Single(), Single(), Single());

        public int Int7Bit()
        {
            int value = 0;
            for (int shift = 0; shift < 35; shift += 7)
            {
                byte b = Byte();
                value |= (b & 0x7F) << shift;
                if ((b & 0x80) == 0) return value < 0 ? throw Inconsistent("entier de longueur négatif") : value;
            }
            throw Inconsistent("entier de longueur mal formé");
        }

        public string String()
        {
            int length = Int7Bit();
            if (length > MaxStringBytes) throw Inconsistent($"chaîne de {length} octets (maximum {MaxStringBytes})");
            try { return StrictUtf8.GetString(Take(length)); }
            catch (ArgumentException) { throw Inconsistent("chaîne UTF-8 invalide"); }
        }
    }
}
