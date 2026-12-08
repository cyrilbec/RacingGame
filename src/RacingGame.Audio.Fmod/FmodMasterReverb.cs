namespace RacingGame.Audio.Fmod;

/// <summary>SFXREVERB DSP on the master channel group, driven by <see cref="ReverbParams"/> (contrat-reverb.md).</summary>
internal sealed class FmodMasterReverb : IDisposable
{
    private const float BypassBelowDb = -60f, RelativeStep = 0.005f;
    private FMOD.ChannelGroup _master;
    private FMOD.DSP _dsp;
    private bool _attached, _bypassed;
    private readonly float[] _last = new float[9];
    private bool _written;

    /// <summary>Returns null (and logs) when the DSP cannot be created: the mix then plays dry.</summary>
    public static FmodMasterReverb? TryCreate(FMOD.System system, FMOD.ChannelGroup master, int index, Action<string>? log)
    {
        FmodMasterReverb reverb = new() { _master = master };
        try
        {
            if (system.createDSPByType(FMOD.DSP_TYPE.SFXREVERB, out reverb._dsp) != FMOD.RESULT.OK) throw new InvalidOperationException("createDSP reverb");
            reverb._dsp.setParameterFloat((int)FMOD.DSP_SFXREVERB.DRYLEVEL, 0f);
            reverb._dsp.setParameterFloat((int)FMOD.DSP_SFXREVERB.HFREFERENCE, 5000f);
            reverb._dsp.setParameterFloat((int)FMOD.DSP_SFXREVERB.LOWSHELFGAIN, 0f);
            if (master.addDSP(index, reverb._dsp) != FMOD.RESULT.OK) { reverb._dsp.release(); throw new InvalidOperationException("addDSP reverb"); }
            reverb._attached = true;
            reverb._dsp.setBypass(true);
            reverb._bypassed = true;
            return reverb;
        }
        catch (InvalidOperationException e)
        {
            log?.Invoke($"FMOD reverb unavailable ({e.Message}); mix stays dry.");
            return null;
        }
    }

    public void Set(in ReverbParams p, bool enabled)
    {
        if (!_attached) return;
        bool bypass = !enabled || !(p.WetDb >= BypassBelowDb);
        if (bypass != _bypassed) { _dsp.setBypass(bypass); _bypassed = bypass; }
        if (bypass) return;
        Write(0, FMOD.DSP_SFXREVERB.DECAYTIME, p.DecayMs);
        Write(1, FMOD.DSP_SFXREVERB.EARLYDELAY, p.EarlyDelayMs);
        Write(2, FMOD.DSP_SFXREVERB.LATEDELAY, p.LateDelayMs);
        Write(3, FMOD.DSP_SFXREVERB.HFDECAYRATIO, p.HfDecayRatioPct);
        Write(4, FMOD.DSP_SFXREVERB.DIFFUSION, p.DiffusionPct);
        Write(5, FMOD.DSP_SFXREVERB.DENSITY, p.DensityPct);
        Write(6, FMOD.DSP_SFXREVERB.HIGHCUT, p.HighCutHz);
        Write(7, FMOD.DSP_SFXREVERB.EARLYLATEMIX, p.EarlyLateMixPct);
        Write(8, FMOD.DSP_SFXREVERB.WETLEVEL, p.WetDb);
        _written = true;
    }

    private void Write(int slot, FMOD.DSP_SFXREVERB parameter, float value)
    {
        if (!float.IsFinite(value)) return;
        float last = _last[slot];
        // WetDb changes are compared in dB steps; the others relatively (0,5 %).
        bool changed = !_written || (slot == 8 ? MathF.Abs(value - last) > 0.05f : MathF.Abs(value - last) > RelativeStep * MathF.Max(MathF.Abs(last), 1f));
        if (!changed) return;
        _dsp.setParameterFloat((int)parameter, value);
        _last[slot] = value;
    }

    public void Dispose()
    {
        if (!_attached) return;
        _attached = false;
        _master.removeDSP(_dsp);
        _dsp.release();
    }
}
