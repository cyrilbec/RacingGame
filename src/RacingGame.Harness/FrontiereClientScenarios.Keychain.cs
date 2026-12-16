using RacingGame.Session;
using System.Numerics;
using RacingGame.Host;

namespace RacingGame.Harness;

public static partial class FrontiereClientScenarios
{
    /// <summary>
    /// Godot renvoie les volumes de contact de la peluche avec les ancrages à chaque image : les mêmes valeurs ne remettent pas le pendule au
    /// repos. Deux sessions « Base » identiques, volumes envoyés une fois ou à chaque image : même état publié.
    /// </summary>
    public static void VerifyKeychainContactsResent()
    {
        const int Images = 200;
        KeychainView once = Play(false), resent = Play(true);
        Require(once.TwistRad != 0f && once.PositionMeters == resent.PositionMeters && once.VelocityMps == resent.VelocityMps && once.TwistRad == resent.TwistRad,
            $"peluche après {Images} images : envoi unique {once.PositionMeters}, torsion {once.TwistRad} ; renvoi à chaque image {resent.PositionMeters}, torsion {resent.TwistRad}");
        Console.WriteLine($"    peluche : torsion {once.TwistRad:F5} rad, identique avec volumes renvoyés à chaque image");

        static KeychainView Play(bool resend)
        {
            string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-keychain-resent-"));
            Directory.CreateDirectory(userData);
            try
            {
                SteppedHost pace = new();
                using GameHost host = GameHost.Create(BaseOptions(GameHostScenarios.FindClientRoot(), userData, pace));
                host.Compose();
                BaseSetup(host);
                using SteppedHost running = pace.Start(host);
                long keys = 0;
                FrameView view = default;
                for (int i = 0; i < Images; i++)
                {
                    BaseStep(host, i, ref keys);
                    if (resend) host.Commands.SetKeychainContacts(new KeychainContactsCommand(null, null, new Vector3(0f, -.1f, 0f), Vector3.UnitY));
                    host.Tick(Frame, ref view);
                    pace.Advance(Frame);
                }
                return view.Keychain;
            }
            finally
            {
                try { Directory.Delete(userData, recursive: true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    public const double FrameSeconds = Frame;

    /// <summary>Options de la session « fonctionnalités : désactivées » : celles du client factice, sans adversaire, sans eau (conditions sèches).</summary>
    public static HostOptions PhysicalOptions(string clientRoot, string userData, SteppedHost pace, IDriverCommandSource driver) =>
        Options(clientRoot, userData, pace, driver);
}
