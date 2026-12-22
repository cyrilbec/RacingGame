using System.Runtime.InteropServices;
using RacingGame.Session;

namespace RacingGame.Audio.Fmod;

/// <summary>
/// Canal tactile : un second système FMOD Core, ouvert sur le périphérique choisi (<c>setDriver</c> avant <c>init</c>), indépendant du
/// système du jeu (son moteur Studio, vibrations de caisse). Un générateur DSP y rend le signal de <see cref="HapticSynth"/> sans
/// allocation ni verrou. Le périphérique doit être distinct de la sortie du jeu, sans quoi le signal se mélange au son.
/// </summary>
/// <remarks>Jamais essayé sur un vibreur réel ni sur un second périphérique : à contrôler en jeu.</remarks>
public sealed class FmodHapticOutput : IHapticOutput
{
    private static readonly FMOD.DSP_CREATE_CALLBACK CreateCallback = CreateDsp;
    private static readonly FMOD.DSP_PROCESS_CALLBACK ProcessCallback = ProcessDsp;
    private static IntPtr s_pending;

    private readonly HapticSynth _synth;
    private FMOD.System _system;
    private FMOD.DSP _dsp;
    private FMOD.ChannelGroup _master, _group;
    private FMOD.DSP_DESCRIPTION _description;
    private GCHandle _handle;
    private bool _created, _attached, _disposed, _paused;

    /// <summary>Noms des périphériques de sortie de FMOD, dans l'ordre de ses pilotes ; vide si FMOD n'est pas disponible.</summary>
    public static IReadOnlyList<string> ListDevices()
    {
        try
        {
            // La résolution de fmod.dll est posée une seule fois par le constructeur statique du backend du jeu.
            System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(FmodCoreAudioBackend).TypeHandle);
            if (FMOD.Factory.System_Create(out FMOD.System system) != FMOD.RESULT.OK) return [];
            try
            {
                if (system.getNumDrivers(out int count) != FMOD.RESULT.OK) return [];
                List<string> names = new(count);
                for (int i = 0; i < count; i++)
                    if (system.getDriverInfo(i, out string name, 256, out _, out _, out _, out _) == FMOD.RESULT.OK) names.Add(name);
                return names;
            }
            finally { system.release(); }
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException or TypeInitializationException)
        {
            return [];
        }
    }

    /// <summary>Ouvre le périphérique de ce nom (exact, sinon contenant ce texte, sans tenir compte de la casse) ; null, avec un message, s'il manque.</summary>
    public static FmodHapticOutput? TryOpen(string deviceName, CabinVibrationSpec? vehicleSpec, float gain, Action<string>? log)
    {
        try
        {
            IReadOnlyList<string> devices = ListDevices();
            int index = -1;
            for (int i = 0; i < devices.Count && index < 0; i++)
                if (string.Equals(devices[i], deviceName, StringComparison.OrdinalIgnoreCase)) index = i;
            for (int i = 0; i < devices.Count && index < 0 && deviceName.Length > 0; i++)
                if (devices[i].Contains(deviceName, StringComparison.OrdinalIgnoreCase)) index = i;
            if (index < 0)
            {
                log?.Invoke($"Canal tactile : périphérique audio « {deviceName} » introuvable ; canal désactivé.");
                return null;
            }
            return new FmodHapticOutput(index, vehicleSpec, gain);
        }
        catch (Exception exception) when (exception is InvalidOperationException or DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            log?.Invoke($"Canal tactile indisponible : {exception.GetBaseException().Message}");
            return null;
        }
    }

    private FmodHapticOutput(int driver, CabinVibrationSpec? vehicleSpec, float gain)
    {
        try
        {
            Check(FMOD.Factory.System_Create(out _system), "System_Create");
            _created = true;
            Check(_system.setDriver(driver), "setDriver");
            Check(_system.init(8, FMOD.INITFLAGS.NORMAL, IntPtr.Zero), "init");
            Check(_system.getSoftwareFormat(out int rate, out _, out _), "getSoftwareFormat");
            _synth = new HapticSynth(vehicleSpec, rate is >= 8000 and <= 192000 ? rate : 48000);
            _synth.SetGain(gain);
            _handle = GCHandle.Alloc(_synth);
            _description = new FMOD.DSP_DESCRIPTION
            {
                pluginsdkversion = FMOD.CONSTANTS.PLUGIN_SDK_VERSION,
                name = new byte[32],
                version = 0x00010000,
                mode = FMOD.DSP_MODE.GENERATOR,
                defaultcooldown = FMOD.CONSTANTS.DSP_COOLDOWN_INFINITE,
                inchannels = 0,
                outchannels = 2,
                create = CreateCallback,
                process = ProcessCallback
            };
            byte[] name = System.Text.Encoding.UTF8.GetBytes("RacingGame Haptic");
            Array.Copy(name, _description.name, Math.Min(name.Length, _description.name.Length - 1));
            Volatile.Write(ref s_pending, GCHandle.ToIntPtr(_handle));
            Check(_system.createDSP(ref _description, out _dsp), "createDSP");
            Check(_system.getMasterChannelGroup(out _master), "getMasterChannelGroup");
            Check(_system.createChannelGroup("RacingGame Haptic", out _group), "createChannelGroup");
            Check(_group.addDSP(FMOD.CHANNELCONTROL_DSP_INDEX.TAIL, _dsp), "addDSP");
            Check(_master.addGroup(_group), "addGroup");
            _attached = true;
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public bool IsAvailable => !_disposed && _attached;

    public void Attach(CabinVibrationQueue? queue) => _synth.Suspension.Attach(queue);

    public void SetLevels(in HapticLevels levels, float engineHz) => _synth.SetLevels(in levels, engineHz);

    public void SetPaused(bool paused)
    {
        if (!IsAvailable || paused == _paused) return;
        Check(_master.setPaused(paused), "setPaused");
        _paused = paused;
    }

    public void Reset(long attempt) => _synth.Suspension.Reset(attempt);

    public void Update()
    {
        if (IsAvailable) Check(_system.update(), "update");
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_attached) { _group.removeDSP(_dsp); _group.release(); _attached = false; }
        if (_dsp.hasHandle()) _dsp.release();
        if (_created)
        {
            _system.close();
            _system.release();
            _created = false;
        }
        if (_handle.IsAllocated) _handle.Free();
    }

    private static void Check(FMOD.RESULT result, string operation)
    {
        if (result != FMOD.RESULT.OK) throw new InvalidOperationException($"FMOD Core (canal tactile) {operation} failed: {result}.");
    }

    private static FMOD.RESULT CreateDsp(ref FMOD.DSP_STATE state)
    {
        IntPtr pending = Volatile.Read(ref s_pending);
        if (pending == IntPtr.Zero) return FMOD.RESULT.ERR_INVALID_PARAM;
        state.plugindata = pending;
        return FMOD.RESULT.OK;
    }

    private static unsafe FMOD.RESULT ProcessDsp(ref FMOD.DSP_STATE state, uint length, ref FMOD.DSP_BUFFER input, ref FMOD.DSP_BUFFER output)
    {
        if (state.plugindata == IntPtr.Zero || output.buffer == IntPtr.Zero || output.numchannels <= 0) return FMOD.RESULT.ERR_INVALID_PARAM;
        HapticSynth synth = System.Runtime.CompilerServices.Unsafe.As<HapticSynth>(GCHandle.FromIntPtr(state.plugindata).Target)!;
        float* samples = (float*)output.buffer;
        int channels = output.numchannels;
        synth.BeginBlock((int)length);
        for (uint frame = 0; frame < length; frame++)
        {
            synth.NextSample(out float left, out float right);
            int offset = (int)frame * channels;
            if (channels == 1) samples[offset] = Clamp((left + right) * .5f);
            else
            {
                samples[offset] = Clamp(left);
                samples[offset + 1] = Clamp(right);
                for (int channel = 2; channel < channels; channel++) samples[offset + channel] = 0f;
            }
        }
        return FMOD.RESULT.OK;
    }

    private static float Clamp(float value) => float.IsFinite(value) ? Math.Clamp(value, -1f, 1f) : 0f;
}
