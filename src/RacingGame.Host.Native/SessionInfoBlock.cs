using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

namespace RacingGame.Host.Native;

/// <summary>Miroir de <c>rg_wheel_nodes</c> (rg_host.h) : ordre AvG, AvD, ArG, ArD.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RgWheelNodes
{
    public byte* Name0, Name1, Name2, Name3;
}

/// <summary>Miroir de <c>rg_vehicle_info</c> (rg_host.h).</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RgVehicleInfo
{
    public byte* Id, DisplayName, Model;
    public RgWheelNodes Wheels, Brakes;
    public byte* SteeringWheel;
    public Vector3 SpawnPosition;
    public Quaternion SpawnRotation;
    public float WheelRadiusM, FrontTrackM, RearTrackM, FrontAxleOffsetM, RearAxleOffsetM;
}

/// <summary>Miroir de <c>rg_stage_info</c> (rg_host.h).</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RgStageInfo
{
    public byte* Id;
    public float RoadLengthM, StartStationM, FinishStationM;
    public int CheckpointCount;
    public float* CheckpointStationsM;
}

/// <summary>Miroir de <c>rg_session_info</c> (rg_host.h).</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RgSessionInfo
{
    public uint StructSize;
    public RgVehicleInfo Vehicle;
    public RgStageInfo Stage;
    public int OpponentCount;
    public RgVehicleInfo* Opponents;
    public byte* LastReplayPath;     // API 18 : chemin de last.rgreplay, NULL si absent
    public byte* FfbStatusLabels;    // plan 72 : libellés de rg_ffb_sample.status, un par ligne, NULL si absent
}

/// <summary>
/// Bloc natif unique de <c>rg_host_session_info</c> : structures, puis chaînes UTF-8 terminées par 0 et
/// tableaux <c>float</c> à la suite. Libéré par <see cref="Dispose"/>.
/// </summary>
internal sealed unsafe class SessionInfoBlock : IDisposable
{
    // Les nœuds ne figurent pas dans VisualNodesInfo : ce sont les noms que le client Godot cherche sous la racine du modèle
    // (VehicleView.cs, OpponentVehicleView.cs). Les étriers (« <roue>Caliper », absents du modèle de la Porsche) restent NULL.
    internal static readonly string[] WheelNodeNames = ["WheelFrontLeft", "WheelFrontRight", "WheelRearLeft", "WheelRearRight"];
    internal const string SteeringWheelNodeName = "SteeringWheel";

    private byte* _block;

    private SessionInfoBlock() { }

    /// <summary>Pointeur du <c>rg_session_info</c> ; valable jusqu'à <see cref="Dispose"/>.</summary>
    public RgSessionInfo* Info => (RgSessionInfo*)_block;

    public static SessionInfoBlock Build(SessionInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);
        nuint size = Write(info, null);
        byte* block = (byte*)NativeMemory.AlignedAlloc(size, 16);
        try
        {
            NativeMemory.Clear(block, size);
            Write(info, block);
        }
        catch
        {
            NativeMemory.AlignedFree(block);
            throw;
        }
        return new SessionInfoBlock { _block = block };
    }

    /// <summary>Écrit dans <paramref name="block"/> (ou compte seulement s'il est nul) et rend la taille totale.</summary>
    private static nuint Write(SessionInfo info, byte* block)
    {
        nuint pos = 0;
        byte* Alloc(nuint size, nuint align)
        {
            pos = (pos + align - 1) & ~(align - 1);
            byte* p = block == null ? null : block + pos;
            pos += size;
            return p;
        }
        byte* Str(string? s)
        {
            if (s is null) return null;
            int n = Encoding.UTF8.GetByteCount(s);
            byte* p = Alloc((nuint)n + 1, 1);
            if (p != null)
            {
                fixed (char* c = s) Encoding.UTF8.GetBytes(c, s.Length, p, n);
                p[n] = 0;
            }
            return p;
        }
        void Vehicle(VehicleInfo v, RgVehicleInfo* o)
        {
            if (o == null) { Measure(v); return; }
            o->Id = Str(v.Id);
            o->DisplayName = Str(v.DisplayName);
            o->Model = Str(v.Visual.Model);
            o->Wheels = new RgWheelNodes
            {
                Name0 = Str(WheelNodeNames[0]), Name1 = Str(WheelNodeNames[1]),
                Name2 = Str(WheelNodeNames[2]), Name3 = Str(WheelNodeNames[3])
            };
            o->SteeringWheel = Str(SteeringWheelNodeName);
            o->SpawnPosition = v.Spawn.Position;
            o->SpawnRotation = v.Spawn.Rotation;
            o->WheelRadiusM = v.Dynamics.WheelRadiusMeters;
            o->FrontTrackM = v.Dynamics.FrontTrackMeters;
            o->RearTrackM = v.Dynamics.RearTrackMeters;
            o->FrontAxleOffsetM = v.Dynamics.FrontAxleOffsetMeters;
            o->RearAxleOffsetM = v.Dynamics.RearAxleOffsetMeters;
        }
        void Measure(VehicleInfo v)
        {
            Str(v.Id); Str(v.DisplayName); Str(v.Visual.Model);
            for (int i = 0; i < 4; i++) Str(WheelNodeNames[i]);
            Str(SteeringWheelNodeName);
        }

        RgSessionInfo* s = (RgSessionInfo*)Alloc((nuint)sizeof(RgSessionInfo), 16);
        int count = info.Opponents.Count;
        RgVehicleInfo* opponents = (RgVehicleInfo*)Alloc((nuint)(sizeof(RgVehicleInfo) * count), 8);
        if (s != null)
        {
            s->StructSize = (uint)sizeof(RgSessionInfo);
            s->OpponentCount = count;
            s->Opponents = count == 0 ? null : opponents;
        }
        byte* lastReplay = Str(info.LastReplayPath);
        if (s != null) s->LastReplayPath = lastReplay;
        byte* ffbLabels = Str(info.FfbStatusLabels);
        if (s != null) s->FfbStatusLabels = ffbLabels;
        Vehicle(info.Vehicle, s == null ? null : &s->Vehicle);
        for (int i = 0; i < count; i++) Vehicle(info.Opponents[i], opponents == null ? null : opponents + i);

        StageInfo st = info.Stage;
        byte* id = Str(st.Id);
        int cp = st.CheckpointStations.Count;
        float* stations = (float*)Alloc((nuint)(sizeof(float) * cp), 4);
        if (s != null)
        {
            s->Stage.Id = id;
            s->Stage.RoadLengthM = st.RoadLengthMeters;
            s->Stage.StartStationM = st.StartStation;
            s->Stage.FinishStationM = st.FinishStation;
            s->Stage.CheckpointCount = cp;
            s->Stage.CheckpointStationsM = cp == 0 ? null : stations;
            for (int i = 0; i < cp; i++) stations[i] = st.CheckpointStations[i];
        }
        return pos;
    }

    public void Dispose()
    {
        byte* b = _block;
        _block = null;
        if (b != null) NativeMemory.AlignedFree(b);
    }
}
