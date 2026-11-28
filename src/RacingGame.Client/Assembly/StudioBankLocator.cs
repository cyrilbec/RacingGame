using Godot;
using RacingGame.Audio;
using RacingGame.Audio.Fmod;
using RacingGame.Client.Vehicle;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;
using RacingGame.Physics;

namespace RacingGame.Client;

/// <summary>Finds the Studio banks of a vehicle package for the FMOD audio backend.</summary>
internal static class StudioBankLocator
{
    internal static StudioBankSource? Load(AudioProfile profile, string vehiclePackagePath)
    {
        if (profile.BankPath is not { } relative) return null;
        try
        {
            string directory = vehiclePackagePath[..(vehiclePackagePath.LastIndexOf('/') + 1)];
            List<StudioBankSource> masters = new();
            foreach (string master in profile.StudioMasterBanks ?? Array.Empty<string>())
                if (ResolveBank(directory + master) is { } m) masters.Add(m);
                else GD.PushWarning($"Studio master bank '{master}' not found; continuing without it.");
            if (ResolveBank(directory + relative) is { } source) return source with { Masters = masters };
            GD.PushWarning($"Studio bank '{directory + relative}' not found; no engine sound.");
        }
        catch (Exception exception)
        {
            GD.PushWarning($"Studio bank unavailable; no engine sound: {exception.GetBaseException().Message}");
        }
        return null;
    }

    private static StudioBankSource? ResolveBank(string path)
    {
        string disk = ProjectSettings.GlobalizePath(path);
        if (System.IO.File.Exists(disk)) return new StudioBankSource(disk, null);
        byte[] bytes = Godot.FileAccess.GetFileAsBytes(path);
        return bytes.Length > 0 ? new StudioBankSource(null, bytes) : null;
    }
}
