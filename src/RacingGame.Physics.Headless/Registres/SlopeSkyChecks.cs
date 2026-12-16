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

/// <summary>Contrôles de dévers, de frontend, de ciel, d'hôte et d'architecture.</summary>
internal static class SlopeSkyChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("mode photo : optique et état", PhotoModeScenarios.Verify);
        c.Run("host : gamehost (Create, Start, 120 Tick, zéro allocation, Dispose sans thread, empreinte au bit contre SessionComposer)", GameHostScenarios.Verify);
        c.Run("host : gamehost, peluche (volumes de contact renvoyés à chaque image : même état qu'après un envoi unique)", FrontiereClientScenarios.VerifyKeychainContactsResent);
        c.Run("garde-fous : builds négatifs de G1 à G7 et témoins conformes", GardeFousScenarios.Verify);
    }
}
