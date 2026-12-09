using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Host;
using RacingGame.Host.Presentation;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Scénarios du plan 71 (prompt 01) : valeurs publiées par l'hôte pour la parité Unreal. Valeurs attendues recalculées ici depuis les règles de Godot
/// citées en commentaire ; elles échouent tant que les sous-vues de <see cref="FrameView"/> restent vides.
/// </summary>
internal static class FrontierePariteScenarios
{
    private const string VehicleId = "2024_porsche_992_gt3_r";
    private const string StageId = "sebring";
    private const double Frame = 1d / 60d;
    private const float Tolerance = 1e-4f;

    /// <summary>Torse, tête et angles de la vue du pilote : <c>VehicleDriverMotion</c> (Godot) = <see cref="DriverBodyDynamics"/> à la force spécifique du modèle, fois <c>ViewMotionPercent</c> / 100 (<c>VehicleView.HeadOffset</c>).</summary>
    public static void VerifyDriverAndView()
    {
        (float Percent, int[] Frames)[] cases = [(0f, [90]), (100f, [60, 120]), (200f, [60, 120])];
        string clientRoot = GameHostScenarios.FindClientRoot();
        int checkedCases = 0;
        float maxHead = 0f;
        foreach ((float percent, int[] frames) in cases)
        {
            string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-parite-pilote-"));
            Directory.CreateDirectory(userData);
            try
            {
                SteppedHost pace = new();
                HostOptions options = new()
                {
                    LoopOptions = pace.LoopOptions,
                    Content = new DirectoryHostContent(clientRoot, userData, HostEngine.Godot),
                    VehicleId = VehicleId,
                    StageId = StageId,
                    WindowHandle = 0,
                    DriverOverride = new ScriptedDriver(Script()),
                    Log = (level, message) => { if (level == HostLogLevel.Error) Console.Error.WriteLine("host : " + message); },
                };
                using GameHost host = GameHost.Create(options);
                host.Compose();
                host.Settings.SetViewMotion(percent);
                using SteppedHost running = pace.Start(host);
                DriverBodyDynamics reference = new();
                FrameView view = default;
                for (int i = 1; i <= frames[^1]; i++)
                {
                    host.Tick(Frame, ref view);
                    if (view.Dynamics.Motion.IsValid != 0)
                        reference.Step((float)Frame, HostCoordinates.ToGodotPosition(view.Dynamics.Motion.SpecificForce));
                    pace.Advance(Frame);
                    if (!frames.Contains(i)) continue;
                    float scale = percent / 100f;
                    Vector3 torso = reference.TorsoOffsetMeters * scale, head = reference.HeadOffsetMeters * scale;
                    Vector3 angles = reference.HeadAnglesRad * scale;
                    string where = $"{percent:F0} % image {i}";
                    Require(view.View.ViewMotionPercent == percent, $"{where} : ViewMotionPercent {view.View.ViewMotionPercent}");
                    Require(Near(view.Driver.TorsoOffsetMeters, torso), $"{where} : torse {view.Driver.TorsoOffsetMeters} (attendu {torso})");
                    Require(Near(view.Driver.HeadOffsetMeters, head), $"{where} : tête {view.Driver.HeadOffsetMeters} (attendu {head})");
                    Require(MathF.Abs(view.Driver.HeadPitchRad - angles.X) < Tolerance && MathF.Abs(view.Driver.HeadRollRad - angles.Z) < Tolerance,
                        $"{where} : tangage {view.Driver.HeadPitchRad} roulis {view.Driver.HeadRollRad} (attendus {angles.X} et {angles.Z})");
                    maxHead = MathF.Max(maxHead, head.Length());
                    checkedCases++;
                }
            }
            finally
            {
                try { Directory.Delete(userData, recursive: true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        Require(maxHead > 1e-3f, $"le script doit déplacer la tête (maximum {maxHead} m) : sinon la comparaison ne prouve rien");
        Console.WriteLine($"    pilote et vue : {checkedCases} cas (0, 100 et 200 %), tête max {maxHead * 1000f:F1} mm");
    }

    /// <summary>
    /// Abri de la caméra sous un passage : passage synthétique dont les valeurs viennent de l'ancien premier passage d'Imola (circuit retiré) (centre (383,92 ; -205,79 ; -14,25),
    /// direction (-0,066798 ; 0,997769 ; 0), 2,5 m de long, 26 m de large, plafond 4 m, biais 0). Règle de Godot <c>RainParticles.ShelterUnderpasses</c> :
    /// dedans si |avance| &lt; demi-longueur, |côté| &lt; demi-largeur et hauteur &lt; plafond ; ici 1 dedans, 0 dehors.
    /// </summary>
    public static void VerifyShelter()
    {
        Vector3 center = new(383.92f, -205.79f, -14.25f), forward = new(-0.066798f, 0.997769f, 0f);
        (string Name, float Along, float Height, float Expected)[] cases =
        [
            ("dedans, au centre", 0f, 2f, 1f),
            ("au bord, dedans (avance 1,15 m sur 1,25)", 1.15f, 2f, 1f),
            ("dehors, derrière le bord (avance 1,35 m)", 1.35f, 2f, 0f),
            ("dehors, au-dessus du plafond", 0f, 4.5f, 0f),
        ];
        // Les passages sont fournis par le scénario (Fill ne lit aucune scène) : passage synthétique, valeurs données ci-dessus.
        FrameInputs inputs = new(Shelters: [new UnderpassInfo(51.7f, center, forward, 2.5f, 26f, 4.0f, 0f, 0f)]);
        foreach ((string name, float along, float height, float expected) in cases)
        {
            Vector3 position = center + forward * along + new Vector3(0f, 0f, height);
            CameraPose camera = new(position, Quaternion.Identity, 60f);
            FrameView view = default;
            FrameViewBuilder.Fill(default(VehicleFrame), default, 1, 1, 0d, in camera, new EngineCoordinates(EngineAxes.Godot), ref view, in inputs);
            Require(MathF.Abs(view.WeatherFx.CameraSheltered01 - expected) < Tolerance, $"abri {name} : {view.WeatherFx.CameraSheltered01} (attendu {expected})");
        }
        Console.WriteLine("    abri de pluie : 4 positions (dedans, bord, dehors, au-dessus) comparées à la règle de Godot");
    }

    private static bool Near(Vector3 a, Vector3 b) => (a - b).Length() < Tolerance;

    private static DriverInputs[] Script()
    {
        DriverInputs[] commands = new DriverInputs[60_000];
        for (int i = 0; i < commands.Length; i++)
        {
            double seconds = i / 1000d;
            commands[i] = new DriverInputs
            {
                RequestedGear = seconds < 1.5 ? 1 : 2,
                Throttle = seconds < .2 ? 0f : 1f,
                SteeringWheelAngleRad = seconds is > 1.0 and < 1.8 ? 0.5f : 0f,
                Brake = seconds is > 1.8 and < 2.0 ? .6f : 0f,
            };
        }
        return commands;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
