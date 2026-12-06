namespace RacingGame.Host;

public enum OptionKind : byte { Toggle = 0, Integer = 1, Real = 2, Choice = 3, Command = 4 }

public enum OptionApply : byte { Immediate = 0, NextAttempt = 1, NextStart = 2, NextLaunch = 3 }

public enum OptionSetStatus : byte { Applied = 0, Pending = 1, Clamped = 2, Rejected = 3, ReadOnly = 4 }

/// <summary>Qualité de rendu (jumelle de <c>RenderQualitySettings</c> : Bas, Moyen, Haut, Ultra).</summary>
public enum HostRenderQuality : byte { Low = 0, Medium = 1, High = 2, Ultra = 3 }

/// <summary>Effets graphiques désactivables ; la valeur est le rang du bit, jamais réordonnée.</summary>
public enum HostRenderEffect
{
    AlphaHash = 0, AutoExposure = 1, VolumetricClouds = 2, CloudShadows = 3, Sdfgi = 4, VolumetricFog = 5,
    MotionBlur = 6, HeatHaze = 7, Scatter = 8, RoadProbes = 9, SurfaceFamilies = 10, FarShadows = 11,
    ColorGrade = 12, FilmFinish = 13, Ssao = 14, Ssil = 15, Ssr = 16, WindTrees = 17,
    WindBranches = 18, WindGrass = 19, WindImpostors = 20, WindWake = 21,
}

/// <summary>Mode d'affichage : plein écran sans bordure, jamais exclusif.</summary>
public enum HostDisplayMode : byte { Windowed = 0, Fullscreen = 1 }

public readonly record struct OptionValue(double Number, string? Choice)
{
    public static OptionValue Of(double n) => new(n, null);
    public static OptionValue Of(bool b) => new(b ? 1d : 0d, null);
    public static OptionValue Of(string choiceId) => new(0d, choiceId);
    public bool AsBool => Number != 0;
}

public sealed record OptionChoice(string Id, string Label);

public sealed record OptionDescriptor(string Id, string Group, string Label, OptionKind Kind,
    OptionApply Apply, double Min, double Max, double Step, string Unit);

public readonly record struct OptionState(OptionValue Value, bool Visible, bool Enabled, IReadOnlyList<OptionChoice> Choices);

public readonly record struct OptionSetResult(OptionSetStatus Status, OptionValue Value);

/// <summary>Le lecteur du launcher ne connaît que cette interface.</summary>
public interface IOptionCatalog
{
    IReadOnlyList<string> Groups { get; }
    string GroupLabel(string group);
    IReadOnlyList<OptionDescriptor> Descriptors { get; }
    OptionState GetState(string id);
    OptionSetResult Set(string id, OptionValue value);
    bool IsReadOnly { get; }
    long Revision { get; }
}
