using EngineSound;
using EngineSound.Sim;

// Sans argument : simulateur. « --export <véhicule>|all » : WAV et script FMOD sans interface.
// « --capture <png> » : image de l'atelier ; « --sim-check <png> <wav> [véhicule] » : conduite scriptée du simulateur, sans audio.
// « --fit <véhicule> <wav>… [--save] » : calage sur des enregistrements, écrit dans vehicle.json avec --save.
Project project = Project.Find();
if (args is ["--export", var which])
{
    foreach (string id in which == "all" ? project.Vehicles() : [which])
    {
        FmodExport.Export(project, id, LoopSet.Render(project.Preset(id), project.Recordings(id)));
        File.WriteAllText(Path.Combine(project.Output(id), "export.ok"), DateTime.Now.ToString("s"));
    }
    return;
}

if (args is ["--fit", var vehicle, .. var rest])
{
    EnginePreset preset = project.Preset(vehicle);
    List<Recording> recordings = rest.Where(a => a != "--save").Select(f => Recording.Load(Path.GetFullPath(f), preset)).ToList();
    foreach (Recording r in recordings)
        Console.WriteLine($"{r.Name} : {r.Rpm:0} tr/min, {(r.OnLoad ? "en charge" : "à vide")}, {(r.Interior ? "habitacle" : "extérieur")}{(r.Note.Length > 0 ? $" ({r.Note})" : "")}");
    System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
    FitResult result = Calibration.Fit(preset, recordings);
    Console.WriteLine($"écart {result.Before:0.00} -> {result.After:0.00} en {watch.Elapsed.TotalSeconds:0} s");
    Console.WriteLine(Tunable.ToJson(result.Spec, "", Environment.NewLine));
    if (rest.Contains("--save")) project.SaveEngine(vehicle, result.Spec);
    return;
}

Thread ui = new(() =>
{
    ApplicationConfiguration.Initialize();
    if (args is ["--capture", var png])
    {
        MainForm workshop = new(project);
        workshop.Shown += async (_, _) =>
        {
            await workshop.SelfCapture(Path.GetFullPath(png));
            workshop.Close();
        };
        Application.Run(workshop);
        return;
    }
    SimulatorForm form = new(project);
    if (args is ["--sim-check", var image, var sound, .. var chosen])
        form.Shown += (_, _) =>
        {
            Console.WriteLine(form.SelfCheck(Path.GetFullPath(image), Path.GetFullPath(sound), chosen.FirstOrDefault()));
            form.Close();
        };
    else
        form.Shown += (_, _) => form.Start();
    Application.Run(form);
});
ui.SetApartmentState(ApartmentState.STA);
ui.Start();
ui.Join();
