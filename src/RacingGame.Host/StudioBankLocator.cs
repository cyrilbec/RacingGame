using RacingGame.Audio;
using RacingGame.Frontend.Content;

namespace RacingGame.Host;

/// <summary>Finds the Studio banks of a vehicle package through the content store, for the FMOD audio backend.</summary>
internal static class StudioBankLocator
{
    /// <param name="packageDirectory">Dossier du paquet, relatif au contenu (« vehicles/x »), sans « / » final.</param>
    internal static StudioBankSource? Load(IContentStore store, AudioProfile profile, string packageDirectory, Action<string> warn)
    {
        if (profile.BankPath is not { } relative) return null;
        try
        {
            string directory = packageDirectory + "/";
            List<StudioBankSource> masters = new();
            foreach (string master in profile.StudioMasterBanks ?? Array.Empty<string>())
                if (ResolveBank(store, directory + master) is { } m) masters.Add(m);
                else warn($"Studio master bank '{master}' not found; continuing without it.");
            if (ResolveBank(store, directory + relative) is { } source) return source with { Masters = masters };
            warn($"Studio bank '{directory + relative}' not found; no engine sound.");
        }
        catch (Exception exception)
        {
            warn($"Studio bank unavailable; no engine sound: {exception.GetBaseException().Message}");
        }
        return null;
    }

    private static StudioBankSource? ResolveBank(IContentStore store, string path)
    {
        if (store is IFileBackedContentStore backed && backed.TryGetDiskPath(path, out string disk)) return new StudioBankSource(disk, null);
        if (!store.FileExists(path)) return null;
        using Stream stream = store.OpenRead(path);
        using MemoryStream copy = new();
        stream.CopyTo(copy);
        return copy.Length > 0 ? new StudioBankSource(null, copy.ToArray()) : null;
    }
}
