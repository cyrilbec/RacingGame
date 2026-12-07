using System.Runtime.InteropServices;
using System.Text;

namespace RacingGame.Host.Native;

/// <summary>Miroir de <c>rg_host_options</c> (rg_host.h) : même disposition que la structure C.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RgHostOptions
{
    public uint StructSize;
    public byte* ContentRoot;
    public byte* UserDataDir;
    public byte* VehicleId;
    public byte* StageId;
    public byte* ReplayPath;
    public nint WindowHandle;
    public byte Engine;
    public byte Audio;
    public byte Focused;
    public byte OwnsUserData;
    public delegate* unmanaged[Cdecl]<int, nint, int> IsKeyDown;
    public delegate* unmanaged[Cdecl]<int, byte*, nint, void> Log;
    public nint User;
    public byte* SessionPath;
    public byte* LinkName;
    public byte OfflineStep;
    public byte ReplayCameras;
    public byte SimulatedControls;

    /// <summary>Copie les chaînes et enveloppe les rappels ; <see cref="ArgumentException"/> si la structure est invalide.</summary>
    internal readonly NativeHostOptions ToManaged()
    {
        if (StructSize != (uint)sizeof(RgHostOptions)) throw new ArgumentException($"struct_size {StructSize} (attendu {sizeof(RgHostOptions)}).");
        if (!Enum.IsDefined((HostEngine)Engine)) throw new ArgumentException($"engine {Engine} inconnu.");
        if (Audio > 1 || Focused > 1) throw new ArgumentException("audio et focused valent 0 ou 1.");
        if (OfflineStep > 1) throw new ArgumentException("offline_step vaut 0 ou 1.");
        if (ReplayCameras > 1) throw new ArgumentException("replay_cameras vaut 0 ou 1.");
        if (SimulatedControls > 1) throw new ArgumentException("simulated_controls vaut 0 ou 1.");
        nint user = User;
        delegate* unmanaged[Cdecl]<int, nint, int> isKeyDown = IsKeyDown;
        delegate* unmanaged[Cdecl]<int, byte*, nint, void> log = Log;
        return new NativeHostOptions
        {
            ContentRoot = Required(ContentRoot, "content_root"),
            UserDataDirectory = Optional(UserDataDir),
            VehicleId = Optional(VehicleId),
            StageId = Optional(StageId),
            ReplayPath = Optional(ReplayPath),
            WindowHandle = WindowHandle,
            Engine = (HostEngine)Engine,
            Audio = Audio != 0,
            Focused = Focused != 0,
            IsKeyDown = isKeyDown == null ? null : key => isKeyDown(key, user) != 0,
            Log = log == null ? null : (level, message) => Invoke(log, (int)level, message, user),
            OwnsUserData = OwnsUserData != 0,
            SessionPath = Optional(SessionPath),
            LinkName = Optional(LinkName),
            OfflineStep = OfflineStep != 0,
            ReplayCameras = ReplayCameras != 0,
            SimulatedControls = SimulatedControls != 0,
        };
    }

    private static string? Optional(byte* text) => text == null ? null : Marshal.PtrToStringUTF8((nint)text);

    private static string Required(byte* text, string name) =>
        Optional(text) is { Length: > 0 } s ? s : throw new ArgumentException($"{name} est requis.");

    private static void Invoke(delegate* unmanaged[Cdecl]<int, byte*, nint, void> log, int level, string message, nint user)
    {
        byte[] bytes = new byte[Encoding.UTF8.GetByteCount(message) + 1];
        Encoding.UTF8.GetBytes(message, 0, message.Length, bytes, 0);
        fixed (byte* p = bytes) log(level, p, user);
    }
}
