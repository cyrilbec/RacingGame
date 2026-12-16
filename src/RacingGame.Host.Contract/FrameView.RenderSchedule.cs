using System.Runtime.InteropServices;

namespace RacingGame.Host;

/// <summary>
/// Planning de rafraîchissement décidé par l'hôte (version 26) : quelles images redessinent les rétroviseurs et la sonde de
/// reflet de la carrosserie. Écrit par <c>RenderScheduleFeature</c> ; les clients lisent sans réinterpréter la cadence.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct RenderScheduleView
{
    /// <summary>Images publiées depuis l'ouverture de la séance ou le dernier Reset ; 0 à la première.</summary>
    public uint Frame;
    /// <summary>1 : les rétroviseurs peuvent être redessinés cette image.</summary>
    public byte MirrorsDue;
    /// <summary>1 : le cube de reflet de la carrosserie est à redessiner (sonde propre à Godot).</summary>
    public byte ProbeDue;
}
