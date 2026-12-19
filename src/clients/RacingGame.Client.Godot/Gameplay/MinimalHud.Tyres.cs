using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Gameplay;

/// <summary>Textes composés du HUD (pneus, aéro, groupe motopropulseur) : recomposés seulement quand les valeurs affichées changent.</summary>
public partial class MinimalHud
{
    private static readonly Color FlatColor = new(1f, 0.55f, 0.15f), WearColor = new(0.93f, 0.70f, 0.36f);
    private static readonly StringName FontColor = "font_color";
    private static readonly System.Globalization.CultureInfo French = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
    private readonly int[] _tempKey = [int.MinValue, int.MinValue, int.MinValue, int.MinValue];
    private readonly (int, int) [] _wearKey = [(int.MinValue, 0), (int.MinValue, 0), (int.MinValue, 0), (int.MinValue, 0)];
    private readonly Color[] _tempColor = new Color[4];
    private readonly bool[] _tempColorSet = new bool[4], _flatShown = new bool[4], _flatSet = new bool[4];
    private (int, int, int, int, int, int) _optimalKey = (int.MinValue, 0, 0, 0, 0, 0);
    private (int, int, int, int, int) _aeroKey = (-1, 0, 0, 0, 0);
    private (int, int, int, int, int, int, int) _powertrainKey = (-1, 0, 0, 0, 0, 0, 0);
    private string? _statusShown;

    private static int Round(float value) => float.IsFinite(value) ? (int)MathF.Round(value) : int.MinValue;

    private void PresentStatus(in FrameView view, string transmission, string? diagnostic)
    {
        string status = (view.Stage.Flags & 4) == 0 ? "Physique inactive" : diagnostic ?? transmission;
        if (!ReferenceEquals(_statusShown, status)) { _statusShown = status; _status!.Text = status; }
    }

    private void PresentTyreTexts(in FrameView view)
    {
        ref readonly TyresView tyres = ref view.Tyres;
        bool hasMeans = (tyres.Presence & 1) != 0, hasWear = (tyres.Presence & (1 << 2)) != 0;
        bool hasCells = (tyres.Presence & (1 << 4)) != 0, hasFlatSpot = (tyres.Presence & (1 << 5)) != 0;
        System.Numerics.Vector4 tireTemperaturesC = tyres.TemperatureC, tireWear01 = tyres.Wear01, windowValues = tyres.OptimalTemperatureC,
            tireFlatSpotDepthMm = tyres.FlatSpotDepthMm;
        PresentAero(in tyres);
        PresentPowertrain(in view.Powertrain);
        bool frontWindowValid = hasCells && float.IsFinite(windowValues.X) && float.IsFinite(windowValues.Y) && windowValues.X < windowValues.Y;
        bool rearWindowValid = hasCells && float.IsFinite(windowValues.Z) && float.IsFinite(windowValues.W) && windowValues.Z < windowValues.W;
        ref readonly HudView hud = ref view.Hud;
        for (int i = 0; i < _tireDrawings.Length; i++)
        {
            _tireDrawings[i].SetTireBands(in hud, i);
            float mean = hasMeans ? tireTemperaturesC[i] : float.NaN;
            Color meanColor = ToColor(hud.TireTiles[i]);
            int tempKey = Round(mean);
            if (tempKey != _tempKey[i])
            {
                _tempKey[i] = tempKey;
                _compose.Clear();
                if (float.IsFinite(mean)) _compose.Append(mean, "0").Append('°'); else _compose.Append("—°");
                _tireTempLabels[i].Text = _composed.Of(_compose);
            }
            if (!_tempColorSet[i] || _tempColor[i] != meanColor)
            {
                _tempColorSet[i] = true;
                _tempColor[i] = meanColor;
                _tireTempLabels[i].AddThemeColorOverride(FontColor, meanColor);
            }
            float normalizedWear = hasWear && float.IsFinite(tireWear01[i]) ? Math.Clamp(tireWear01[i], 0f, 1f) : float.NaN;
            // Plat au-delà de 0,1 mm : suffixe orange sur la ligne d'usure, rien sans donnée.
            float flatMm = hasFlatSpot && float.IsFinite(tireFlatSpotDepthMm[i]) ? tireFlatSpotDepthMm[i] : float.NaN;
            bool showFlat = flatMm > 0.1f;
            (int, int) wearKey = (float.IsFinite(normalizedWear) ? (int)MathF.Round(normalizedWear * 100f) : int.MinValue, showFlat ? (int)MathF.Round(flatMm * 10f) : -1);
            if (wearKey != _wearKey[i])
            {
                _wearKey[i] = wearKey;
                _compose.Clear();
                if (float.IsFinite(normalizedWear)) _compose.Append(MathF.Round(normalizedWear * 100f), "0").Append('%'); else _compose.Append("—%");
                if (showFlat) _compose.Append(" · plat ").Append(flatMm, "0.0", French);
                _tireWearLabels[i].Text = _composed.Of(_compose);
            }
            if (!_flatSet[i] || _flatShown[i] != showFlat)
            {
                _flatSet[i] = true;
                _flatShown[i] = showFlat;
                _tireWearLabels[i].AddThemeColorOverride(FontColor, showFlat ? FlatColor : WearColor);
            }
        }
        if (_tireOptimalLabel is null) return;
        (int, int, int, int, int, int) optimalKey = (Round(windowValues.X) * (frontWindowValid ? 1 : 0) + (frontWindowValid ? 0 : int.MinValue + 1),
            Round(windowValues.Y), Round(windowValues.Z) * (rearWindowValid ? 1 : 0) + (rearWindowValid ? 0 : int.MinValue + 1), Round(windowValues.W),
            frontWindowValid ? 1 : 0, rearWindowValid ? 1 : 0);
        if (optimalKey == _optimalKey) return;
        _optimalKey = optimalKey;
        _compose.Clear().Append("AV ");
        if (frontWindowValid) _compose.Append(windowValues.X, "0").Append('–').Append(windowValues.Y, "0"); else _compose.Append('—');
        _compose.Append(" · AR ");
        if (rearWindowValid) _compose.Append(windowValues.Z, "0").Append('–').Append(windowValues.W, "0"); else _compose.Append('—');
        _compose.Append(" °C");
        _tireOptimalLabel.Text = _composed.Of(_compose);
    }

    private void PresentAero(in TyresView tyres)
    {
        if (_activeAero is null) return;
        bool shown = tyres.AeroCount > 0;
        if (_activeAero.Visible != shown) _activeAero.Visible = shown;
        if (!shown) return;
        // Pourcentage entier affiché (P0) : clé sur les ouvertures arrondies au point de pourcentage, quatre au plus.
        int count = tyres.AeroCount;
        (int, int, int, int, int) key = (count, PercentOf(in tyres, 0, count), PercentOf(in tyres, 1, count), PercentOf(in tyres, 2, count), PercentOf(in tyres, 3, count));
        if (key == _aeroKey) return;
        _aeroKey = key;
        _compose.Clear().Append("AÉRO  ").Append(tyres.AeroOpenings.X, "P0");
        for (int index = 1; index < count; index++)
            _compose.Append("  ·  ").Append(tyres.AeroOpenings[index], "P0");
        _activeAero.Text = _composed.Of(_compose);
    }

    private static int PercentOf(in TyresView tyres, int index, int count) =>
        index < count && index < 4 ? Round(tyres.AeroOpenings[index] * 100f) : 0;

    /// <summary>Push-to-pass quota and hybrid charge published by the host (<see cref="PowertrainView"/>); hidden without either block.</summary>
    private void PresentPowertrain(in PowertrainView powertrain)
    {
        if (_powertrain is null) return;
        bool p2p = powertrain.PushToPassPresent != 0, hybrid = powertrain.HybridPresent != 0;
        bool shown = p2p || hybrid;
        if (_powertrain.Visible != shown) _powertrain.Visible = shown;
        if (!shown) return;
        int mode = (p2p ? 1 : 0) | (hybrid ? 2 : 0) | (powertrain.PushToPassActive != 0 ? 4 : 0);
        (int, int, int, int, int, int, int) key = (mode, p2p ? Round(powertrain.PushToPassRemainingSeconds * 10f) : 0,
            p2p ? Round(powertrain.PushToPassCooldownSeconds * 10f) : 0, hybrid ? Round(powertrain.HybridEnergy01 * 100f) : 0,
            hybrid ? Round(powertrain.HybridEnergyKj) : 0, hybrid ? Round(powertrain.HybridPowerKw) : 0, 0);
        if (key == _powertrainKey) return;
        _powertrainKey = key;
        System.Globalization.CultureInfo fr = French;
        _compose.Clear();
        if (p2p)
        {
            _compose.Append("P2P  ").Append(powertrain.PushToPassRemainingSeconds, "0.0", fr).Append(" s · ");
            if (powertrain.PushToPassActive != 0) _compose.Append("ACTIF");
            else if (powertrain.PushToPassCooldownSeconds > 0f) _compose.Append("attente ").Append(powertrain.PushToPassCooldownSeconds, "0.0", fr).Append(" s");
            else _compose.Append("prêt");
        }
        if (hybrid)
        {
            if (_compose.Length > 0) _compose.Append("   ");
            _compose.Append("CHARGE  ").Append(powertrain.HybridEnergy01 * 100f, "0", fr).Append(" % (").Append(powertrain.HybridEnergyKj, "0", fr)
                .Append(" kJ) · ").Append(powertrain.HybridPowerKw, "+0;-0;0", fr).Append(" kW");
        }
        _powertrain.Text = _composed.Of(_compose);
    }
}
