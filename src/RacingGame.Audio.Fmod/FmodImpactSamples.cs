using RacingGame.Audio;

namespace RacingGame.Audio.Fmod;

/// <summary>FMOD playback of the body-impact samples (<see cref="ImpactSampleBank"/>): main thread only, at most six voices.</summary>
internal sealed class FmodImpactSamples
{
    private const int MaxVoices = 6;
    private readonly FMOD.System _system;
    private readonly ImpactSampleBank _bank;
    private readonly FMOD.ChannelGroup _group;
    private readonly FMOD.Sound[][] _sounds;
    private readonly FMOD.Channel[] _channels = new FMOD.Channel[MaxVoices];
    private int _next;

    private FmodImpactSamples(FMOD.System system, ImpactSampleBank bank, FMOD.ChannelGroup group, FMOD.Sound[][] sounds)
    {
        _system = system;
        _bank = bank;
        _group = group;
        _sounds = sounds;
    }

    /// <summary>Null when the bank is empty (no manifest, no usable file).</summary>
    public static FmodImpactSamples? Load(FMOD.System system, FMOD.ChannelGroup master, string? directory, Action<string>? log)
    {
        ImpactSampleBank bank = ImpactSampleBank.Load(directory, log);
        if (bank.IsEmpty) return null;
        if (system.createChannelGroup("RacingGame Impacts", out FMOD.ChannelGroup group) != FMOD.RESULT.OK || master.addGroup(group) != FMOD.RESULT.OK)
        {
            log?.Invoke("Impact samples: channel group unavailable, sample layer disabled.");
            return null;
        }
        FMOD.Sound[][] sounds = new FMOD.Sound[bank.Sets.Count][];
        for (int i = 0; i < sounds.Length; i++)
        {
            string[] files = bank.Sets[i].Files;
            sounds[i] = new FMOD.Sound[files.Length];
            for (int j = 0; j < files.Length; j++)
            {
                FMOD.RESULT r = system.createSound(files[j], FMOD.MODE.CREATESAMPLE | FMOD.MODE._2D, out sounds[i][j]);
                if (r != FMOD.RESULT.OK) log?.Invoke($"Impact samples: '{files[j]}' unreadable ({r}), ignored.");
            }
        }
        return new FmodImpactSamples(system, bank, group, sounds);
    }

    /// <summary>True when a sample played (the modal layer then drops to half level).</summary>
    public bool Play(in ImpactTrigger trigger)
    {
        bool played = PlayOne(_bank.Select(trigger.Material, trigger.Strength01, trigger.Seed), in trigger);
        played |= PlayOne(_bank.SelectBody(trigger.Strength01, trigger.Seed >> 3), in trigger);
        return played;
    }

    private bool PlayOne((int SetIndex, int FileIndex) pick, in ImpactTrigger trigger)
    {
        if (pick.SetIndex < 0) return false;
        FMOD.Sound sound = _sounds[pick.SetIndex][pick.FileIndex];
        if (!sound.hasHandle()) return false;
        FMOD.Channel old = _channels[_next];
        if (old.hasHandle()) old.stop();
        if (_system.playSound(sound, _group, true, out FMOD.Channel channel) != FMOD.RESULT.OK) return false;
        float strength = Math.Clamp(trigger.Strength01, 0f, 1f);
        channel.setVolume(Math.Clamp(trigger.Gain, 0f, 8f) * MathF.Pow(strength, .8f));
        channel.setPitch(1f + (((trigger.Seed * 2654435761u) >> 8 & 0xFFFF) / 65535f * 2f - 1f) * .04f);
        channel.setPaused(false);
        _channels[_next] = channel;
        _next = (_next + 1) % MaxVoices;
        return true;
    }
}
