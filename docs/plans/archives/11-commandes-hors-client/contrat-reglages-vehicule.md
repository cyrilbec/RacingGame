# Contrat — réglages du véhicule

Lu par le prompt 02. Un prompt peut ajouter des membres, pas en renommer.

Fichiers : `src/RacingGame.Controls/CockpitAdjustments.cs` et `VehicleSettingsSession.cs`, namespace `RacingGame.Controls`. `Client/Controls/CockpitCameraSettings.cs` est supprimé.

```csharp
/// Règles pures des réglages de cockpit et du siège ; aucun état, aucun événement.
public static class CockpitAdjustments
{
    // Corps actuel de CockpitCameraSettings.Selection.
    public static CockpitSelection Selection(CockpitSpecs? cockpit, VehicleUserSettings stored);

    // Corps actuel du switch d'AdjustCockpit. Changed = false si le réglage n'existe pas sur ce véhicule :
    // Settings == current, Message = « … non réglable sur ce véhicule ». Sinon Settings est déjà Normalized().
    public static CockpitStep Adjust(CockpitSpecs? cockpit, VehicleUserSettings current, ControlActionKind kind,
        float defaultFrontBrakePercent);

    // Corps actuel d'AdjustSeat, arrondi final compris. SeatReset (ou toute autre valeur) : siège par défaut.
    public static (SeatAdjustment Seat, string Message) AdjustSeat(SeatAdjustment seat, ControlActionKind kind);
}

public readonly record struct CockpitStep(VehicleUserSettings Settings, string Message, bool Changed);

/// Ex-CockpitCameraSettings : stockage par véhicule, sauvegarde différée, événements.
public sealed class VehicleSettingsSession
{
    // API publique identique à CockpitCameraSettings (constructeur, VehicleId, Current, CenterMirrorAdjustable,
    // ConfigureCockpit, Selection, Load, Reload, Tick, NotifyChanged, Announce, AdjustCockpit, AdjustFov,
    // SetInteriorFov, ResetFov, SetViewMotion, SetMirror, SetMirrorCustom, ResetMirrors, AdjustSeat, ResetSeat,
    // Flush, CameraSettingsChanged, CameraFeedback, CockpitChanged). Selection, AdjustCockpit et AdjustSeat
    // délèguent à CockpitAdjustments.
}
```

Comportement à conserver :
- `AdjustCockpit` : `null` sans véhicule ; si `Changed` est faux, seulement `Announce(message)` ; sinon `_library.Set`, `MarkDirty`, `CockpitChanged`, puis `Announce`.
- `AdjustSeat` et les autres réglages passent par `Commit` (`CameraSettingsChanged` puis `CameraFeedback`).
- `ControlsHost.Cockpit` garde son nom ; son type devient `VehicleSettingsSession`.
