using EngineSound;
using EngineSound.Sim;

// Sans argument : simulateur. « --sim-check <png> <wav> [véhicule] » : conduite scriptée du simulateur, sans audio.
Project project = Project.Find();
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
