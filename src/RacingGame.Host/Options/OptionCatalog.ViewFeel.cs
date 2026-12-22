using RacingGame.Frontend;
using RacingGame.Frontend.Settings;

namespace RacingGame.Host;

// Groupe « view », suite : ressenti de la vue (volant virtuel, extrapolation, regard vers le virage, horizon), champ de vision calculé
// d'après l'écran, suivi de tête OpenTrack. Réglages communs à tous les véhicules (view-feel.json, ViewFeelSession).
public sealed partial class OptionCatalog
{
    private static readonly IReadOnlyList<OptionChoice> ScreenCountChoices = [new("1", "1 écran"), new("3", "3 écrans")];

    private ViewFeelSession ViewFeel => Controls.ViewFeel;

    private float ComputedFovDegrees() =>
        ScreenFieldOfView.VerticalDegreesOf(ViewFeel.Current.ScreenDiagonalInches, ViewFeel.Current.ScreenAspect, ViewFeel.Current.EyeDistanceCm);

    private void AddViewFeelToggle(string id, string label, Func<ViewFeelSettings, bool> read, Func<ViewFeelSettings, bool, ViewFeelSettings> write) =>
        Add(new(new(id, "view", label, OptionKind.Toggle, OptionApply.Immediate, 0, 1, 1, ""),
            () => OptionValue.Of(read(ViewFeel.Current)), v => ViewFeel.Update(s => write(s, v.AsBool))));

    private void BuildViewFeel()
    {
        AddViewFeelToggle("view.liveWheel", "Volant virtuel : angle du volant physique", s => s.LiveWheel, (s, v) => s with { LiveWheel = v });
        AddViewFeelToggle("view.extrapolation", "Extrapolation courte de l'image (8 ms au plus)", s => s.Extrapolation, (s, v) => s with { Extrapolation = v });
        Add(new(new("view.lookAhead", "view", "Regard vers le virage", OptionKind.Integer, OptionApply.Immediate, 0, 100, 1, "%"),
            () => OptionValue.Of(Math.Round(ViewFeel.Current.LookAheadPercent)),
            v => ViewFeel.Update(s => s with { LookAheadPercent = (float)v.Number })));
        Add(new(new("view.horizon", "view", "Stabilisation de l'horizon", OptionKind.Integer, OptionApply.Immediate, 0, 100, 1, "%"),
            () => OptionValue.Of(Math.Round(ViewFeel.Current.HorizonStabilizationPercent)),
            v => ViewFeel.Update(s => s with { HorizonStabilizationPercent = (float)v.Number })));

        Add(new(new("view.screen.count", "view", "Écran : nombre d'écrans", OptionKind.Choice, OptionApply.Immediate, 0, 0, 0, ""),
            () => OptionValue.Of(ViewFeel.Current.ScreenCount.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            v => ViewFeel.Update(s => s with { ScreenCount = v.Choice == "3" ? 3 : 1 })) { Choices = () => ScreenCountChoices });
        Add(new(new("view.screen.diagonal", "view", "Écran : diagonale", OptionKind.Real, OptionApply.Immediate,
                ViewFeelSettings.MinDiagonalInches, ViewFeelSettings.MaxDiagonalInches, 0.5, "pouces"),
            () => OptionValue.Of(Math.Round(ViewFeel.Current.ScreenDiagonalInches, 1)),
            v => ViewFeel.Update(s => s with { ScreenDiagonalInches = (float)v.Number })));
        Add(new(new("view.screen.aspect", "view", "Écran : rapport largeur / hauteur", OptionKind.Real, OptionApply.Immediate,
                ViewFeelSettings.MinAspect, ViewFeelSettings.MaxAspect, 0.01, ""),
            () => OptionValue.Of(Math.Round(ViewFeel.Current.ScreenAspect, 2)),
            v => ViewFeel.Update(s => s with { ScreenAspect = (float)v.Number })));
        Add(new(new("view.screen.distance", "view", "Écran : distance de l'œil", OptionKind.Real, OptionApply.Immediate,
                ViewFeelSettings.MinEyeDistanceCm, ViewFeelSettings.MaxEyeDistanceCm, 1, "cm"),
            () => OptionValue.Of(Math.Round(ViewFeel.Current.EyeDistanceCm, 1)),
            v => ViewFeel.Update(s => s with { EyeDistanceCm = (float)v.Number })));
        Add(new(new("view.screen.fov", "view", "Champ de vision vertical calculé", OptionKind.Real, OptionApply.Immediate, 0, 180, 0.1, "°"),
            () => OptionValue.Of(Math.Round(ComputedFovDegrees(), 1)), _ => false) { Enabled = () => false });
        Add(new(new("view.screen.sideAngle", "view", "Triple écran : angle des écrans latéraux (indicatif)", OptionKind.Real, OptionApply.Immediate, 0, 180, 0.1, "°"),
            () => OptionValue.Of(Math.Round(ScreenFieldOfView.TripleSideAngleDegrees(
                ScreenFieldOfView.WidthCm(ViewFeel.Current.ScreenDiagonalInches, ViewFeel.Current.ScreenAspect), ViewFeel.Current.EyeDistanceCm), 1)),
            _ => false) { Enabled = () => false, Visible = () => ViewFeel.Current.ScreenCount == 3 });
        Add(new(new("view.computeFov", "view", "Calculer le champ de vision d'après l'écran", OptionKind.Command, OptionApply.Immediate, 0, 0, 0, ""),
            () => OptionValue.Of(false), _ =>
            {
                float degrees = ComputedFovDegrees();
                if (!(degrees > 0f)) return false;
                _settings.SetInteriorFov(degrees);
                return true;
            }));

        AddViewFeelToggle("view.head.enabled", "Suivi de tête OpenTrack", s => s.HeadTracking, (s, v) => s with { HeadTracking = v });
        Add(new(new("view.head.port", "view", "Suivi de tête : port UDP", OptionKind.Integer, OptionApply.Immediate,
                ViewFeelSettings.MinHeadTrackingPort, ViewFeelSettings.MaxHeadTrackingPort, 1, ""),
            () => OptionValue.Of(ViewFeel.Current.HeadTrackingPort),
            v => ViewFeel.Update(s => s with { HeadTrackingPort = (int)v.Number })));
        AddViewFeelToggle("view.head.allInterfaces", "Suivi de tête : écouter aussi le réseau local", s => s.HeadTrackingAllInterfaces,
            (s, v) => s with { HeadTrackingAllInterfaces = v });
        AddViewFeelToggle("view.head.invertYaw", "Suivi de tête : inverser le lacet", s => s.HeadTrackingInvertYaw, (s, v) => s with { HeadTrackingInvertYaw = v });
        AddViewFeelToggle("view.head.invertPitch", "Suivi de tête : inverser le tangage", s => s.HeadTrackingInvertPitch, (s, v) => s with { HeadTrackingInvertPitch = v });
        AddViewFeelToggle("view.head.invertRoll", "Suivi de tête : inverser le roulis", s => s.HeadTrackingInvertRoll, (s, v) => s with { HeadTrackingInvertRoll = v });
        Add(new(new("view.head.recenter", "view", "Recentrer le suivi de tête", OptionKind.Command, OptionApply.Immediate, 0, 0, 0, ""),
            () => OptionValue.Of(false), _ => { ViewFeel.RequestRecenter(); return true; }));
    }
}
