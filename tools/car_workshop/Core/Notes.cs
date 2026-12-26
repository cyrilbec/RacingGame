using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using RacingGame.Host.Workshop;

namespace CarWorkshop;

/// <summary>Une remarque prise en roulant : <c>note.json</c> et les relevés des dernières secondes, <c>pas.csv</c>.</summary>
public sealed record Note(string Vehicle, string? Stage, DateTime Taken, string Text, string Slot, SortedDictionary<string, double> A, SortedDictionary<string, double> B);

public static class Notes
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true, Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };
    private static readonly (string Name, Func<WorkshopPoint, float> Read)[] Columns =
    [
        ("temps_s", p => p.Time), ("reglage", p => p.Slot), ("volant_rad", p => p.Wheel), ("colonne_nm", p => p.Column), ("lateral_nm", p => p.Lateral),
        ("vertical_nm", p => p.Vertical), ("longitudinal_nm", p => p.Longitudinal), ("consigne_nm", p => p.Output), ("ay_g", p => p.Ay), ("ax_g", p => p.Ax),
        ("vitesse_mps", p => p.Speed), ("accelerateur", p => p.Throttle), ("frein", p => p.Brake), ("derive_avant_rad", p => p.FrontSlip),
        ("derive_arriere_rad", p => p.RearSlip), ("adherence_avant", p => p.FrontGrip), ("adherence_arriere", p => p.RearGrip)
    ];

    public static string Save(Session session, string text)
    {
        DateTime now = DateTime.Now;
        string folder = Project.Output("notes", now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture));
        Directory.CreateDirectory(folder);
        Note note = new(session.Car.Id, session.Hello?.Stage, now, text, session.Slot == 0 ? "A" : "B", session.A.Changes, session.B.Changes);
        File.WriteAllText(Path.Combine(folder, "note.json"), JsonSerializer.Serialize(note, Json));
        StringBuilder csv = new(string.Join(';', Columns.Select(c => c.Name)) + "\n");
        foreach (WorkshopPoint p in session.Points.TakeLast(Session.HistorySeconds * session.Rate))
            csv.AppendJoin(';', Columns.Select(c => c.Read(p).ToString("G6", CultureInfo.InvariantCulture))).Append('\n');
        File.WriteAllText(Path.Combine(folder, "pas.csv"), csv.ToString());
        return folder;
    }

    public static IEnumerable<(string Folder, Note Note)> All()
    {
        string root = Project.Output("notes");
        if (!Directory.Exists(root)) yield break;
        foreach (string folder in Directory.GetDirectories(root).Order())
            if (File.Exists(Path.Combine(folder, "note.json")) && JsonSerializer.Deserialize<Note>(File.ReadAllText(Path.Combine(folder, "note.json")), Json) is { } note)
                yield return (folder, note);
    }
}
