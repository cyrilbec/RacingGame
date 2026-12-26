using System.Text.Json;

namespace CarWorkshop;

/// <summary>Raccourcis en roulant : touche du clavier ou bouton du volant, tel que le jeu le nomme.</summary>
public sealed class Shortcuts
{
    private static string FilePath => Project.Output("raccourcis.json");
    private readonly Dictionary<string, string> _keys;

    public Shortcuts(Session session)
    {
        All =
        [
            new("bascule", "Passer de A à B", "F1", session.Toggle), new("marque", "Retenir ce point", "F2", session.Mark),
            new("retour", "Revenir au point", "F3", session.Return), new("recul", $"Reculer de {RewindSeconds} s", "F4", () => session.Rewind(RewindSeconds)),
            new("moins", "Baisser le réglage choisi", "F5", () => session.Nudge(-1)), new("plus", "Monter le réglage choisi", "F6", () => session.Nudge(1)),
            new("suivant", "Réglage suivant", "F11", () => session.Select(1)), new("note", "Prendre une note", "F12", () => session.Note("Signalé en roulant."))
        ];
        _keys = All.ToDictionary(a => a.Id, a => Keyboard + a.Key);
        try
        {
            if (File.Exists(FilePath) && JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(FilePath)) is { } saved)
                foreach (var (id, key) in saved) if (_keys.ContainsKey(id)) _keys[id] = key;
        }
        catch (Exception e) when (e is IOException or JsonException) { }
    }

    public const string Keyboard = "Clavier · ";
    public const int RewindSeconds = 8;
    public sealed record Shortcut(string Id, string Name, string Key, Action Run);
    public Shortcut[] All { get; }
    /// <summary>Raccourci qui attend sa nouvelle touche.</summary>
    public string? Learning { get; set; }
    public string KeyOf(string id) => _keys[id];

    public void Press(string key)
    {
        if (Learning is { } id)
        {
            Learning = null;
            foreach (string other in _keys.Where(k => k.Value == key).Select(k => k.Key).ToArray()) _keys[other] = "";
            _keys[id] = key;
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(_keys));
            return;
        }
        foreach (Shortcut shortcut in All) if (_keys[shortcut.Id] == key) shortcut.Run();
    }
}
