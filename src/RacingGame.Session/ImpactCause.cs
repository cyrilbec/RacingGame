namespace RacingGame.Session;

/// <summary>What caused an impact: the body or the ground under it, or a wheel (bump stop, landing, kerb).</summary>
public enum ImpactCause : byte { Body, Ground, BumpStop, Landing, KerbStrike }
