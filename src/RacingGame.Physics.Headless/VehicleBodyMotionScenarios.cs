using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;

namespace RacingGame.Physics.Headless;

internal static class VehicleBodyMotionScenarios
{
    public static void RestAndAcceleration()
    {
        VehicleBodyMotion motion = new();
        Require(!motion.IsValid && motion.Velocity == Vector3.Zero &&
            Vector3.Distance(motion.SpecificForce, new Vector3(0f, 0f, 9.80665f)) < 1e-5f,
            "l'état initial doit être au repos avec la gravité de repos");

        motion.Update(State(Vector3.Zero), 0.5f);
        Require(!motion.IsValid, "une seule trame ne suffit pas pour dériver l'accélération");

        motion.Update(State(new Vector3(2f, 0f, 0f)), 0.5f);
        Require(motion.IsValid && Vector3.Distance(motion.Velocity, new Vector3(2f, 0f, 0f)) < 1e-5f &&
            Vector3.Distance(motion.SpecificForce, new Vector3(4f, 0f, 9.80665f)) < 1e-4f &&
            Vector3.Distance(motion.SpecificForceInModel, new Vector3(0f, 9.80665f, -4f)) < 1e-4f,
            "l'accélération longitudinale doit être dérivée en repère caisse et convertie vers les axes modèle");

        motion.Reset();
        Require(!motion.IsValid && motion.Velocity == Vector3.Zero,
            "Reset doit invalider la dérivée et remettre la vitesse à zéro");
    }

    private static VehicleState State(Vector3 velocity) =>
        new(Vector3.Zero, Quaternion.Identity, velocity, Vector3.Zero, 0f, 1);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
