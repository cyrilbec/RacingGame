using EngineSound;
using EngineSound.Sim;

// Sans argument : simulateur. « --sim-check <png> <wav> [véhicule] » : conduite scriptée du simulateur, sans audio.
// « --contacts <dossier> [véhicule] » : un WAV par essai de contact.
Project project = Project.Find();
if (args is ["--contacts", var folder, .. var car])
{
    ContactCheck.Run(project, Path.GetFullPath(folder), car.FirstOrDefault() ?? "porsche_992_gt3_cup");
    return;
}
Thread ui = new(() =>
{
    ApplicationConfiguration.Initialize();
    Application.SetColorMode(SystemColorMode.Dark);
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
