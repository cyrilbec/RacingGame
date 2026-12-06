using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Dirt, wetness, brake dust, scratches and glowing discs of the player's car: integrates the
/// frame data over time and feeds <see cref="VehicleSurfaceMaterials"/>. Nothing is allocated while presenting.
/// </summary>
internal sealed class VehicleSurfaceState(VehicleSurfaceMaterials materials, WaterFilm? film) : IVehicleVisualExtension
{
    private readonly VehicleSurfaceMaterials _materials = materials;
    private readonly WaterFilm? _film = film;
    private float _spray, _front, _top, _dust, _wet, _bugs, _rubber;
    private Vector4 _scratch;
    private bool _frozen;

    /// <summary>Verification: freezes a state (<c>sale</c>, <c>pluie</c>, <c>degats</c>, <c>propre</c>); anything else resumes the integration.</summary>
    internal void Freeze(string state)
    {
        _frozen = true;
        Clear();
        switch (state)
        {
            case "sale": _spray = 0.8f; _front = 0.6f; _top = 0.5f; _dust = 0.7f; _bugs = 0.6f; _rubber = 0.4f; break;
            case "pluie": _wet = 1f; break;
            case "degats": _scratch = new Vector4(0.8f, 0f, 0.6f, 0f); break;
            case "propre": break;
            default: _frozen = false; break;
        }
        Push(0f);
    }

    private void Clear()
    {
        _spray = _front = _top = _dust = _wet = _bugs = _rubber = 0f;
        _scratch = Vector4.Zero;
    }

    public void Reset()
    {
        _film?.Reset();
        if (_frozen) return;
        Clear();
        Push(0f);
        for (int wheel = 0; wheel < 4; wheel++) _materials.SetDiscGlow(wheel, Vector4.Zero);
    }

    public void Present(in VehiclePresentContext context)
    {
        ref readonly VehicleSurfaceView surface = ref context.View.Surface;
        float speed = MathF.Abs(context.View.Dynamics.SpeedMps);
        if (!float.IsFinite(speed)) speed = 0f;
        if (!_frozen)
        {
            _spray = surface.Spray; _front = surface.Front; _top = surface.Top; _dust = surface.Dust;
            _wet = surface.Wet; _bugs = surface.Bugs; _rubber = surface.Rubber;
            _scratch = new Vector4(surface.Scratch, surface.Scratch, surface.Scratch, surface.Scratch);
        }
        _film?.Step(in surface.WaterFilm);
        Push(speed);
        for (int wheel = 0; wheel < 4; wheel++)
        {
            HudColorF glow = surface.DiscGlow[wheel];
            _materials.SetDiscGlow(wheel, new Vector4(glow.R, glow.G, glow.B, glow.Energy));
        }
    }

    private void Push(float speed) => _materials.ApplySurfaceState(_spray, _front, _top, _wet, _dust, _scratch, speed, _film?.Texture, _bugs, _rubber);
}
