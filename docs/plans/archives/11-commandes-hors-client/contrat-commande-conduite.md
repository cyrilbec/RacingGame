# Contrat — commande de conduite

Lu par le prompt 03. Un prompt peut ajouter des membres, pas en renommer.

Fichiers : `src/RacingGame.Controls/DevicePress.cs` et `DrivingCommandMapper.cs`, namespace `RacingGame.Controls`.

```csharp
// Déplacé depuis Controls.DirectInput, champs inchangés.
public readonly record struct DevicePress(DeviceIdentity Device, InputElementId Input, long Timestamp);

public readonly record struct DrivingFrameInput(
    ControlProfile Profile,
    IReadOnlyList<DeviceSample> Samples,
    IReadOnlyList<DevicePress> Presses,     // ordre quelconque ; traitées par Timestamp croissant, tri stable
    long IgnorePressesBefore,
    bool GearConfirmationRequired);

// Effet demandé par un appui ; Notice = texte à annoncer (limiteur, essuie-glace), sinon null.
public readonly record struct DrivingSideAction(ControlActionKind Kind, string? Notice = null);

public sealed class DrivingFrame
{
    public NormalizedDrivingControls Controls { get; }       // Cockpit laissé par défaut : rempli par l'hôte
    public IReadOnlyList<GearRequest> GearRequests { get; }
    public IReadOnlyList<DrivingSideAction> SideActions { get; }  // dans l'ordre des appuis
    public IReadOnlyCollection<DeviceIdentity> HeldGearDevices { get; }
    public bool ResetRequested { get; }
    public bool ToggleInputHud { get; }
}

public sealed class DrivingCommandMapper
{
    public DrivingCommandMapper(CommandGates gates);  // même instance que ControlsHost (BlockHeld, Invalidate)
    public bool PitLimiter { get; }                   // coupé par un appui Reset
    public WiperMode Wipers { get; }                  // conservé au reset
    public int LookDirection { get; }                 // 0 aucun, 1 gauche, 2 droite, 3 arrière
    public DrivingFrame Map(in DrivingFrameInput input);      // objet et listes réutilisés : valides jusqu'au Map suivant
    public static DriverControlSettings Settings(ControlProfile profile);  // ex-ControlsHost.Settings
}
```

Règles :
- `Map` reprend le corps de `PublishDriving` jusqu'à la boucle des appuis incluse : mêmes conditions de filtrage, même ordre, mêmes textes (`WiperModeName` déplacé avec lui).
- Actions produites en `SideActions` : Camera, FreeCamera, Telemetry, FfbSettings, FovIncrease/Decrease, actions Seat*, PitLimiter, WiperModeCycle, WiperSweep, Abs/Tc/BrakeBias/EngineMap/ThrottleShape, DashboardPageNext/Previous. ToggleInputHud fixe `ToggleInputHud`. Les rapports et StartEngine restent dans `GearRequests` et `Controls`.
- Appui Reset : le mapper coupe le limiteur, met `ResetRequested`, arrête la boucle. `SideActions` contient les actions des appuis précédents. `GearRequests` et `ToggleInputHud` sont ignorés par l'hôte.
- Hôte (`ControlsHost.PublishDriving`) : `Map`, puis exécuter `SideActions` dans l'ordre. Si `ResetRequested` : reset, `_attempt`, `Invalidate(true)`, `PublishNeutral`, et c'est tout. Sinon : bascule du HUD, `Controls with { Cockpit = Cockpit.Selection }`, `InputHudUpdated`, `Capture`.
