using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using RacingGame.AI;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Headless;
using RacingGame.Physics.Track;
using RacingGame.Controls.DirectInput;
using RacingGame.Session;
using RacingGame.Audio;

namespace RacingGame.Physics.Headless.Registres;

/// <summary>Contrôles du retour de force issus de la physique (Porsche 992 et textures).</summary>
internal static class FfbPhysicsChecks
{
    public static void Register(SuiteContext c, FfbPhysicsTrace? ffbTrace)
    {

            // Construit au premier contrôle qui le demande : l'enregistrement ne charge rien.
            Lazy<FfbPhysicsScenarios> lazyPorsche = new(() => new(c.LoadSpecs(c.PorscheConfigPath), ffbTrace, 400));
            FfbPhysicsScenarios porsche() => lazyPorsche.Value;
            foreach (float kmh in new[] { 50f, 150f, 250f })
                c.Run($"Porsche 992 GT3 R : volant lâché sans oscillation entretenue à {kmh:F0} km/h", () => porsche().ReleasedWheelStability(kmh));
            foreach (float kmh in new[] { 50f, 150f, 250f })
                c.Run($"Porsche 992 GT3 R : volant lâché stable par la mécanique de direction seule (le processeur n’ajoute plus rien) à {kmh:F0} km/h",
                    () => porsche().ReleasedWheelMechanicsOnly(kmh));
            c.Run("Porsche 992 GT3 R : mesure de la voie physique de l’ABS (niveaux 2, 8, 12 et 0, sec et mouillé)",
                () => FfbPhysicsScenarios.AbsPhysicalPathMeasurement(c.LoadSpecs(c.PorscheConfigPath), ffbTrace));
            c.Run("Porsche 992 GT3 R : ABS ressenti au volant (niveaux 2, 8, 12 et 0, arrêtée, 400, 800, 1 000 et 2 000 Hz)",
                () => FfbPhysicsScenarios.AbsFeltAtWheel(c.LoadSpecs(c.PorscheConfigPath), ffbTrace));
            c.Run("Porsche 992 GT3 R : FFB en physique pure, partition exacte du couple (latéral, vertical, longitudinal)", () => porsche().TorquePartition());
            c.Run("Porsche 992 GT3 R : garde de pureté du FFB, consigne = NominalGain × T + mécanique de direction", () => porsche().PurityReport());
            c.Run("Porsche 992 GT3 R : garde de pureté du FFB, linéarité des curseurs et consigne nulle à l’arrêt", () => porsche().PuritySliders());
            c.Run("Porsche 992 GT3 R : référence « physique seule » du FFB, rapport des écarts par manœuvre (version actuelle contre physique seule)", () => porsche().PhysicsOnlyReferenceReport());
    }
}
