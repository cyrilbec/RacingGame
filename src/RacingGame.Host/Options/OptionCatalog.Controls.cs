using RacingGame.Controls;

namespace RacingGame.Host;

// Groupe « controls » : boîte, embrayage, débattement du volant, HUD des entrées, hub de suspension. Profil de commandes actif.
public sealed partial class OptionCatalog
{
    private static readonly IReadOnlyList<OptionChoice> TransmissionChoices =
        [new(nameof(TransmissionMode.Automatic), "Automatique"), new(nameof(TransmissionMode.Sequential), "Séquentielle"), new(nameof(TransmissionMode.HPattern), "Boîte en H")];

    private static readonly IReadOnlyList<OptionChoice> ClutchChoices =
        [new(nameof(ClutchMode.Assisted), "Assisté"), new(nameof(ClutchMode.Manual), "Manuel")];

    private ControlProfile Profile => Controls.ActiveProfile;

    /// <summary>Applique une copie modifiée du profil actif (même chemin que l'écran des commandes) ; faux si le profil est refusé.</summary>
    private bool ApplyProfile(Action<ControlProfile> edit)
    {
        ControlProfile draft = Profile.Clone();
        edit(draft);
        return Controls.Apply(draft) is null;
    }

    private void BuildControls()
    {
        Add(new(new("controls.transmission", "controls", "Boîte de vitesses", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(Profile.Transmission.ToString()),
            v => ApplyProfile(p => p.Transmission = Enum.Parse<TransmissionMode>(v.Choice!)))
        { Choices = () => TransmissionChoices });
        Add(new(new("controls.clutch", "controls", "Embrayage", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(Profile.Clutch.ToString()),
            v => ApplyProfile(p => p.Clutch = Enum.Parse<ClutchMode>(v.Choice!)))
        { Choices = () => ClutchChoices });
        Add(new(new("controls.wheelRange", "controls", "Débattement du volant", OptionKind.Integer, OptionApply.NextStart,
                OptionBounds.WheelRangeMinDegrees, OptionBounds.WheelRangeMaxDegrees, OptionBounds.WheelRangeStepDegrees, "°"),
            () => OptionValue.Of(Math.Round(Profile.WheelRotationRangeDegrees)),
            v => ApplyProfile(p => p.WheelRotationRangeDegrees = (float)v.Number)));
        Add(new(new("controls.inputHud", "controls", "Commandes dans le HUD", OptionKind.Toggle, OptionApply.Immediate, 0, 1, 1, ""),
            () => OptionValue.Of(Profile.InputHudEnabled), v => ApplyProfile(p => p.InputHudEnabled = v.AsBool)));
        Add(new(new("controls.suspensionHub", "controls", "Hub de suspension", OptionKind.Toggle, OptionApply.Immediate, 0, 1, 1, ""),
            () => OptionValue.Of(Profile.SuspensionHubEnabled), v => ApplyProfile(p => p.SuspensionHubEnabled = v.AsBool)));
    }
}
