using System.Numerics;
using System.Text;

namespace RacingGame.Host.Features;

/// <summary>Un instant de la trace du meilleur tour : temps depuis le départ du chrono, pose de la caisse et mouvement des roues (repère ISO).</summary>
internal struct GhostSample
{
    public float T;
    public Vector3 Position;
    public Quaternion Orientation;
    public Vector4 WheelSteerRad;
    public Vector4 SuspensionMeters;
    public Vector4 WheelSpeedsRadPerSec;
}

/// <summary>Fichier <c>.rgghost</c> du meilleur tour d'un véhicule sur une spéciale (petit-boutiste) : « RGGH », version, identifiants, empreintes, durée, échantillons.</summary>
internal static class GhostFile
{
    public const ushort Version = 1;
    public const int FloatsPerSample = 20;
    public const string Extension = ".rgghost";

    public static string PathOf(string userDataDirectory, string vehicleId, string stageId) =>
        Path.Combine(userDataDirectory, "ghosts", $"{vehicleId}@{stageId}{Extension}");

    /// <summary>Écrit le fichier par un fichier temporaire puis un remplacement : jamais de fichier à moitié écrit.</summary>
    public static void Write(string path, string vehicleId, string stageId, string vehicleSha, string stageSha, double lapSeconds, ReadOnlySpan<GhostSample> samples)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        string temporary = path + ".tmp";
        using (FileStream stream = new(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        using (BinaryWriter writer = new(stream, Encoding.UTF8))
        {
            writer.Write("RGGH"u8);
            writer.Write(Version);
            writer.Write(vehicleId); writer.Write(stageId); writer.Write(vehicleSha); writer.Write(stageSha);
            writer.Write(lapSeconds);
            writer.Write(samples.Length);
            foreach (ref readonly GhostSample s in samples)
            {
                writer.Write(s.T);
                writer.Write(s.Position.X); writer.Write(s.Position.Y); writer.Write(s.Position.Z);
                writer.Write(s.Orientation.X); writer.Write(s.Orientation.Y); writer.Write(s.Orientation.Z); writer.Write(s.Orientation.W);
                Write(writer, s.WheelSteerRad); Write(writer, s.SuspensionMeters); Write(writer, s.WheelSpeedsRadPerSec);
            }
        }
        File.Move(temporary, path, overwrite: true);
    }

    /// <summary>Lit un fichier ; <paramref name="refusal"/> dit pourquoi il est rejeté (identifiant ou empreinte différent, version inconnue, fichier tronqué ou illisible).</summary>
    public static bool TryRead(string path, string vehicleId, string stageId, string vehicleSha, string stageSha, int capacity,
        out GhostSample[] samples, out double lapSeconds, out string? refusal)
    {
        samples = [];
        lapSeconds = 0d;
        refusal = null;
        try
        {
            using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using BinaryReader reader = new(stream, Encoding.UTF8);
            if (reader.ReadBytes(4) is not [(byte)'R', (byte)'G', (byte)'G', (byte)'H']) { refusal = "signature inconnue"; return false; }
            ushort version = reader.ReadUInt16();
            if (version != Version) { refusal = $"version {version} inconnue"; return false; }
            if (reader.ReadString() != vehicleId) { refusal = "autre véhicule"; return false; }
            if (reader.ReadString() != stageId) { refusal = "autre spéciale"; return false; }
            if (reader.ReadString() != vehicleSha) { refusal = "empreinte du véhicule différente"; return false; }
            if (reader.ReadString() != stageSha) { refusal = "empreinte de la spéciale différente"; return false; }
            double seconds = reader.ReadDouble();
            int count = reader.ReadInt32();
            if (count < 2 || count > capacity || !(seconds > 0d)) { refusal = "contenu invalide"; return false; }
            if (stream.Length - stream.Position != (long)count * FloatsPerSample * sizeof(float)) { refusal = "fichier tronqué"; return false; }
            GhostSample[] read = new GhostSample[count];
            for (int i = 0; i < count; i++)
            {
                ref GhostSample s = ref read[i];
                s.T = reader.ReadSingle();
                s.Position = new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                s.Orientation = new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                s.WheelSteerRad = ReadVector4(reader); s.SuspensionMeters = ReadVector4(reader); s.WheelSpeedsRadPerSec = ReadVector4(reader);
            }
            samples = read;
            lapSeconds = seconds;
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or EndOfStreamException or FormatException or ArgumentException)
        {
            refusal = "illisible : " + exception.Message;
            return false;
        }
    }

    private static void Write(BinaryWriter writer, Vector4 v) { writer.Write(v.X); writer.Write(v.Y); writer.Write(v.Z); writer.Write(v.W); }
    private static Vector4 ReadVector4(BinaryReader reader) => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
}
