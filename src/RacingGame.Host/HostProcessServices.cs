namespace RacingGame.Host;

/// <summary>Lecture d'un rejeu : délègue à <see cref="HostReplays"/>.</summary>
internal sealed class HostReplayService : IHostReplays
{
    public bool TryPrepare(IContentSource content, string path, string diskPath, out HostReplayPlayback? playback, out string error) =>
        HostReplays.TryPrepare(HostContent.From(content), path, diskPath, out playback, out error);
}

/// <summary>Dossier utilisateur : délègue à <see cref="HostPaths"/>, <see cref="UserDataMigration"/>, <see cref="HostSettings"/> et <see cref="HostUserData"/>.</summary>
internal sealed class HostUserDataService : IHostUserData, IHostStartup
{
    public string UserDataDirectory(HostEngine engine) => HostPaths.UserDataDirectory(engine);

    public string? ResolveContentRoot(string? explicitRoot) => HostPaths.ResolveContentRoot(explicitRoot);

    public int CopyMissing(string legacyDirectory, string userDataDirectory) => UserDataMigration.CopyMissing(legacyDirectory, userDataDirectory);

    public SessionStart LoadSessionRequest(string contentRoot, string? userDataDirectory, HostEngine engine, IReadOnlyList<string> userArguments)
    {
        DirectoryHostContent content = new(contentRoot, userDataDirectory ?? HostPaths.UserDataDirectory(engine), engine);
        for (int i = 0; i < userArguments.Count; i++)
            if (userArguments[i] == "--replay")
                return ReplayStart(content, i + 1 < userArguments.Count ? userArguments[i + 1] : "");
        SessionRequest request = SessionRequest.TryFromCommandLine(userArguments, out string? path) && path is not null
            ? SessionRequest.Load(path)
            : SessionRequest.LoadLast(content);
        return request.ReplayPath is { } replay ? ReplayStart(content, replay) : request.ToStart();
    }

    // Un rejeu apporte son véhicule, sa spéciale et ses conditions ; un verdict d'avertissement démarre en pause.
    private static SessionStart ReplayStart(IContentSource content, string path)
    {
        if (!HostReplays.TryPrepare(HostContent.From(content), path, path, out HostReplayPlayback? playback, out string error) || playback is null)
            throw new InvalidDataException(error);
        return new SessionStart(playback.VehicleId, playback.StageId, playback.FilePath,
            playback.Verdict == HostReplayVerdict.Avertissement, playback.VerdictMessage);
    }

    public IHostMenuOptions OpenMenu(IContentSource content, nint window) => new MenuOptions(HostUserData.Open(HostContent.From(content), window), content.UserDataDirectory);

    private sealed class MenuOptions(HostUserData data, string userDataDirectory) : IHostMenuOptions
    {
        public IReadOnlyList<OptionDescriptor> Descriptors => data.Options.Descriptors;

        public OptionState GetState(string id) => data.Options.GetState(id);

        public OptionSetResult Set(string id, OptionValue value) => data.Options.Set(id, value);

        public SessionStart SaveSessionRequest()
        {
            SessionRequest request = data.Options.BuildRequest();
            request.Save(Path.Combine(userDataDirectory, SessionRequest.FileName));
            return request.ToStart();
        }

        public void Flush() => data.Flush();

        public void Dispose() => data.Dispose();
    }
}
