namespace RacingGame.Audio;

/// <summary>Studio bank bytes (PCK or res:// exports) or a real file path (streamed by FMOD, preferred for 100+ MB banks).</summary>
public sealed record StudioBankSource(string? FilePath, byte[]? Bytes, IReadOnlyList<StudioBankSource>? Masters = null);
