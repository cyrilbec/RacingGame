namespace RacingGame.Host;

public sealed class UserDataLock : IDisposable
{
    public const string FileName = "session.lock";

    public static UserDataLock? TryAcquire(string userDataDirectory) => throw new NotImplementedException();
    public static bool IsHeld(string userDataDirectory) => throw new NotImplementedException();
    public static bool IsAnyHeld() => throw new NotImplementedException();
    public void Dispose() => throw new NotImplementedException();
}
