using System.Numerics;

namespace RacingGame.Host;

/// <summary>Moteur qui héberge le client : fixe le repère des positions publiées.</summary>
public enum HostEngine : byte { Godot = 0, Unreal = 1, Unity = 2 }
