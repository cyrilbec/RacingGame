using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Aero;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    /// <summary>Full mode: damage factors of the aerodynamics read from the state of the previous step (intact otherwise).</summary>
    private AeroDamageFactors AeroDamage()
    {
        if (!_damageFull) return AeroDamageFactors.Intact;
        ref readonly DamageState damage = ref _damage!.State;
        float shift = damage.SplitterDetached ? _specs.Damage!.Aero.FrontBalanceShiftDetached : 0f;
        return new(damage.FrontDownforceScale, damage.RearDownforceScale, damage.DragScale, shift, damage.CoolingEfficiency01);
    }

    /// <summary>Full mode: torque multiplier of the damaged engine, 1 when intact.</summary>
    private float EngineDamageTorqueScale() =>
        _damageFull ? 1f - _specs.Damage!.Engine.TorqueLossAtFullDamage * _damage!.State.EngineDamage01 : 1f;

    private bool EngineSeized => _damageFull && _damage!.State.EngineSeized;
}
