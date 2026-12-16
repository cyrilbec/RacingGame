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

/// <summary>Contrôles d'enregistrement, de dégâts, de synthèse des chocs et de vibrations.</summary>
internal static class RecordingDamageChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("vibrations des roues dans l’habitacle : filtre, file, rééchantillonnage, stéréo, fondu, robustesse, configuration, Porsche", () => CabinVibrationScenarios.Verify(c.PorscheConfigPath, c.LoadSpecs(c.PorscheConfigPath)));
    }
}
