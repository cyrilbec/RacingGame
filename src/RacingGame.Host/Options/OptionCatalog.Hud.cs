namespace RacingGame.Host;

// Groupe « hud » : éléments de l'affichage tête haute du jeu (commandes, hub de suspension, pneus). Valeurs mémorisées dans le profil de commandes actif.
public sealed partial class OptionCatalog
{
    private void BuildHud()
    {
        Add(new(new("hud.inputs", "hud", "Commandes dans le HUD", OptionKind.Toggle, OptionApply.Immediate, 0, 1, 1, ""),
            () => OptionValue.Of(Profile.InputHudEnabled), v => ApplyProfile(p => p.InputHudEnabled = v.AsBool)));
        Add(new(new("hud.suspension", "hud", "Hub de suspension", OptionKind.Toggle, OptionApply.Immediate, 0, 1, 1, ""),
            () => OptionValue.Of(Profile.SuspensionHubEnabled), v => ApplyProfile(p => p.SuspensionHubEnabled = v.AsBool)));
        Add(new(new("hud.tyres", "hud", "Pneus dans le HUD", OptionKind.Toggle, OptionApply.Immediate, 0, 1, 1, ""),
            () => OptionValue.Of(Profile.TyresHudEnabled), v => ApplyProfile(p => p.TyresHudEnabled = v.AsBool)));
        Add(new(new("hud.standings", "hud", "Classement de course", OptionKind.Toggle, OptionApply.Immediate, 0, 1, 1, ""),
            () => OptionValue.Of(Profile.StandingsHudEnabled), v => ApplyProfile(p => p.StandingsHudEnabled = v.AsBool)));
    }
}
