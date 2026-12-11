using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot;

// Arguments de ligne de commande Godot (après --) : lien du lanceur et adversaires.
public partial class RacingGameRoot
{
    /// <summary>Pipe name of <c>--link name</c> (Godot command line, after <c>--</c>, launcher link); null without the argument (standalone mode).</summary>
    private static string? ReadLinkName()
    {
        string[] args = OS.GetCmdlineUserArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--link") return i + 1 < args.Length ? args[i + 1] : null;
            if (args[i].StartsWith("--link=", StringComparison.Ordinal)) return args[i]["--link=".Length..];
        }
        return null;
    }

    /// <summary>Opponent ids of <c>--opponents id1,id2,…</c> (Godot command line, after <c>--</c>), 31 at most; null without the argument (the session request decides).</summary>
    private static string[]? ReadOpponentIds()
    {
        string[] args = OS.GetCmdlineUserArgs();
        for (int i = 0; i < args.Length; i++)
        {
            string? list = args[i] == "--opponents" ? (i + 1 < args.Length ? args[i + 1] : null)
                : args[i].StartsWith("--opponents=", StringComparison.Ordinal) ? args[i]["--opponents=".Length..] : null;
            if (list is null) continue;
            return [.. list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(OpponentViews.MaxOpponents)];
        }
        return null;
    }
}
