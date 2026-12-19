using System.Globalization;
using System.Text;
using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Gameplay;

/// <summary>Contrôle des textes du HUD (tests/godot/verify_hud_texts.gd) : aucune allocation par image et mêmes textes que l'ancien formatage.</summary>
public partial class MinimalHud
{
    private sealed class FrameHolder { public FrameView View; }
    private string _verifyFirst = "";

    /// <summary>
    /// Présente <paramref name="frames"/> images de valeurs bornées qui varient à chaque image (vitesse, régime, chrono, volant, températures,
    /// usures, fenêtres, aéro, P2P et hybride), d'abord une fois pour chauffer, puis en mesurant les octets alloués par ce fil. Compare ensuite
    /// chaque texte affiché à l'ancien formatage par chaînes. Rend [octets alloués, écarts, images, premier écart].
    /// </summary>
    public global::Godot.Collections.Array HudTextsForVerification(int frames)
    {
        FrameHolder holder = new();
        Utf8Text32[] speed = new Utf8Text32[frames], rpm = new Utf8Text32[frames], gear = new Utf8Text32[frames], steering = new Utf8Text32[frames], road = new Utf8Text32[frames];
        Utf8Text64[] stage = new Utf8Text64[frames];
        string[] stageLines = new string[frames];
        for (int i = 0; i < frames; i++)
        {
            speed[i] = Make32($"{i * 7 % 300:000} km/h");
            rpm[i] = Make32($"RPM  {1000 + i * 53 % 7000:0000}");
            gear[i] = Make32($"GEAR  {1 + i / 90 % 7}");
            steering[i] = Make32(string.Create(French, $"VOLANT {i * 3 % 540:0}°{(i % 2 == 0 ? "G" : "D")}"));
            road[i] = Make32(string.Create(French, $"ROUES {i * 3 % 540 / 10f:0.0}°{(i % 2 == 0 ? "G" : "D")}"));
            stageLines[i] = $"CHRONO  {i * 17 / 6000}:{i * 17 / 100 % 60:00}.{i * 17 % 100:00}  •  {i * 3 % 100}%  •  {i % 12}/12 CP";
            stage[i] = Utf8Text64.From(stageLines[i]);
        }
        int mismatches = 0;
        _verifyFirst = "";
        long allocated = 0;
        for (int pass = 0; pass < 3; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < frames; i++)
            {
                SetFrame(ref holder.View, i, speed, rpm, gear, steering, road, stage);
                Present(in holder.View, "Automatique", null);
                PresentWeather(in holder.View.Hud);
                PresentSteering(in holder.View.Hud);
                PresentPause(i % 400 < 300 ? (byte)0 : (byte)2, 3f - i % 400 % 100 / 40f);
                if (pass == 2 && !Matches(in holder.View, i, speed, rpm, gear, stageLines)) mismatches++;
            }
            if (pass == 1) allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        }
        return new global::Godot.Collections.Array { allocated, mismatches, frames, _verifyFirst };
    }

    private static Utf8Text32 Make32(string text)
    {
        Utf8Text32 value = default;
        Span<byte> bytes = value;
        Encoding.UTF8.GetBytes(text.AsSpan(0, Math.Min(text.Length, 31)), bytes);
        return value;
    }

    private static void SetFrame(ref FrameView view, int i, Utf8Text32[] speed, Utf8Text32[] rpm, Utf8Text32[] gear, Utf8Text32[] steering, Utf8Text32[] road, Utf8Text64[] stage)
    {
        view.Stage.Flags = 4;
        view.Hud.Speed = speed[i];
        view.Hud.Rpm = rpm[i];
        view.Hud.Gear = gear[i];
        view.Hud.Steering = steering[i];
        view.Hud.RoadWheels = road[i];
        view.Hud.Stage = stage[i];
        view.Sky.Mode = 1;
        view.Sky.LocalMinutes = 600f + i * 0.7f;
        ref TyresView tyres = ref view.Tyres;
        tyres.Presence = 1 | 4 | 16 | 32;
        // Valeurs loin des demi-points d'arrondi : la clé arrondie et le format « 0 » donnent le même entier.
        tyres.TemperatureC = new System.Numerics.Vector4(60f + i % 55 + .2f, 60f + (i + 7) % 55 + .2f, 60f + (i + 13) % 55 + .2f, 60f + (i + 29) % 55 + .2f);
        tyres.Wear01 = new System.Numerics.Vector4(i % 100 / 100f + .002f, (i + 5) % 100 / 100f + .002f, (i + 11) % 100 / 100f + .002f, (i + 17) % 100 / 100f + .002f);
        tyres.OptimalTemperatureC = new System.Numerics.Vector4(80f + i / 5 % 10 + .2f, 100f + i / 7 % 10 + .2f, 78f + i / 3 % 10 + .2f, 98f + i / 11 % 10 + .2f);
        tyres.FlatSpotDepthMm = new System.Numerics.Vector4(i % 30 / 10f + .01f, 0f, (i + 3) % 20 / 10f + .01f, 0f);
        tyres.AeroCount = 1 + i / 40 % 4;
        tyres.AeroOpenings = new System.Numerics.Vector4(i % 100 / 100f + .002f, (i + 20) % 100 / 100f + .002f, (i + 40) % 100 / 100f + .002f, (i + 60) % 100 / 100f + .002f);
        ref PowertrainView power = ref view.Powertrain;
        power.PushToPassPresent = (byte)(i / 50 % 4 is 1 or 3 ? 1 : 0);
        power.HybridPresent = (byte)(i / 50 % 4 is 2 or 3 ? 1 : 0);
        power.PushToPassActive = (byte)(i / 20 % 3 == 0 ? 1 : 0);
        power.PushToPassRemainingSeconds = i % 120 / 10f + .01f;
        power.PushToPassCooldownSeconds = i / 30 % 2 == 0 ? 0f : i % 90 / 10f + .01f;
        power.HybridEnergy01 = i % 100 / 100f + .002f;
        power.HybridEnergyKj = i % 4000 + .2f;
        power.HybridPowerKw = i % 200 - 100f + .2f;
    }

    private bool Matches(in FrameView view, int i, Utf8Text32[] speed, Utf8Text32[] rpm, Utf8Text32[] gear, string[] stageLines)
    {
        bool ok = true;
        void Check(string name, string? shown, string expected)
        {
            if (shown == expected) return;
            ok = false;
            if (_verifyFirst.Length == 0) _verifyFirst = $"image {i} {name} : « {shown} » au lieu de « {expected} »";
        }
        Check("vitesse", _speed!.Text, speed[i].Text());
        Check("régime", _rpm!.Text, rpm[i].Text());
        Check("rapport", _gear!.Text, gear[i].Text());
        int minutes = (int)MathF.Round(view.Sky.LocalMinutes) % 1440;
        Check("chrono", _stageLine!.Text, $"{stageLines[i]}  {minutes / 60:00}:{minutes % 60:00}");
        Check("volant", _steeringAngle!.Text, $"{view.Hud.Steering.Text()} · {view.Hud.RoadWheels.Text()}");
        ref readonly TyresView tyres = ref view.Tyres;
        for (int wheel = 0; wheel < 4; wheel++)
        {
            Check($"température {wheel}", _tireTempLabels[wheel].Text, $"{tyres.TemperatureC[wheel]:0}°");
            string wear = $"{MathF.Round(tyres.Wear01[wheel] * 100f):0}%";
            if (tyres.FlatSpotDepthMm[wheel] > 0.1f) wear += string.Create(French, $" · plat {tyres.FlatSpotDepthMm[wheel]:0.0}");
            Check($"usure {wheel}", _tireWearLabels[wheel].Text, wear);
        }
        System.Numerics.Vector4 w = tyres.OptimalTemperatureC;
        Check("fenêtres", _tireOptimalLabel!.Text, $"AV {w.X:0}–{w.Y:0} · AR {w.Z:0}–{w.W:0} °C");
        string aero = $"AÉRO  {tyres.AeroOpenings.X:P0}";
        for (int index = 1; index < tyres.AeroCount; index++) aero += $"  ·  {tyres.AeroOpenings[index]:P0}";
        Check("aéro", _activeAero!.Text, aero);
        ref readonly PowertrainView p = ref view.Powertrain;
        if (p.PushToPassPresent != 0 || p.HybridPresent != 0)
        {
            string text = "";
            if (p.PushToPassPresent != 0)
            {
                string state = p.PushToPassActive != 0 ? "ACTIF" : p.PushToPassCooldownSeconds > 0f ? string.Create(French, $"attente {p.PushToPassCooldownSeconds:0.0} s") : "prêt";
                text = string.Create(French, $"P2P  {p.PushToPassRemainingSeconds:0.0} s · {state}");
            }
            if (p.HybridPresent != 0)
                text += (text.Length > 0 ? "   " : "") + string.Create(French, $"CHARGE  {p.HybridEnergy01 * 100f:0} % ({p.HybridEnergyKj:0} kJ) · {p.HybridPowerKw:+0;-0;0} kW");
            Check("groupe motopropulseur", _powertrain!.Text, text);
        }
        return ok;
    }
}
