using System.Numerics;

namespace RacingGame.Physics.Contracts;

/// <summary>Solveur qui accepte un vent uniforme (repère monde ISO 8855) avant chaque pas ; la densité de l'air ne change pas.</summary>
public interface IWindReceiver
{
    void SetWind(Vector3 velocityMps);
}
