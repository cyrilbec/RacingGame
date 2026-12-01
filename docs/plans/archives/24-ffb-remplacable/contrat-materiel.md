# Contrat — matériel injecté et runtime déplacé

Lu par les prompts 02, 03. Un prompt peut ajouter un membre, pas en renommer.

## `RacingGame.Session/CadenceTimer.cs`

`public sealed class CadenceTimer : WaitHandle` : déplacement **à l'identique** de `WindowsWheelPlatform.CadenceTimer` (`Controls.DirectInput/WindowsWheelPlatform.cs` ~l.22-53), espace de noms `RacingGame.Session`, avec ses deux `DllImport` `kernel32` (`CreateWaitableTimerExW`, `SetWaitableTimer`). Constantes, `SpinMargin`, repli `Thread.Sleep` : inchangés. `DirectInputWheelService` (~l.255) l'utilise depuis `Session`.

## `RacingGame.Controls/IForceFeedbackHardware.cs`

```csharp
public interface IForceFeedbackHardware : IForceFeedbackOutput, IDisposable
{
    string? OutputIssue { get; }
    void SelectOutput(DeviceIdentity? target, int? actuator, long now, bool acquire);
    void ReleaseOutput();
}

public readonly record struct ForceFeedbackHardwareContext(
    nint Window, Func<bool> HasFocus, Action<IForceFeedbackHardware, long> Tick,
    int FrequencyHz, int? BatchFrequencyHz, Func<bool>? WaitForPhysics);

public delegate IForceFeedbackHardware ForceFeedbackHardwareFactory(ForceFeedbackHardwareContext context);
```

- Le matériel possède son thread et appelle `Tick(this, now)` à sa cadence, après `WaitForPhysics()` s'il est fourni : c'est le comportement actuel de `DirectInputWheelService.Run` (~l.230-255).
- `DirectInputWheelService : IControlBackend, IForceFeedbackHardware` ; ajout de `public static IForceFeedbackHardware Create(ForceFeedbackHardwareContext c)` : `new(c.Window, c.HasFocus, (s, now) => c.Tick(s, now), c.FrequencyHz, c.BatchFrequencyHz) { WaitForPhysics = c.WaitForPhysics }`. Même ordre qu'aujourd'hui : thread démarré par le constructeur, `WaitForPhysics` affecté juste après (runtime ~l.48-49).

## `ForceFeedbackRuntime` déplacé dans `RacingGame.Controls`

- Fichier `src/RacingGame.Controls/ForceFeedbackRuntime.cs`, espace de noms `RacingGame.Controls` ; `UnavailableForceFeedbackOutput` déplacé avec lui. Ancien fichier supprimé (`git mv` puis modification).
- Constructeur : `(ProfileFfb settings, nint window, ForceFeedbackHardwareFactory? hardware, bool focused, SimulationRate rate, ForceFeedbackRate ffbRate = default)`. `hardware` non nul remplace `native == true` : le runtime appelle `hardware(new(window, () => !_stopped && Volatile.Read(ref _state).Focused, Tick, ffbHz, rate.BatchFrequencyHz, _followsBatches ? WaitForPhysics : null))`. `null` : thread simulé actuel, avec `CadenceTimer` de `Session`.
- `DirectInputWheelService?` devient `IForceFeedbackHardware?` dans `Tick`, `Preview`, `FinishTest`, `SelectOutput`. Renommages publics : `DirectInput` → `Hardware` (`IForceFeedbackHardware?`), `HasDirectInput` → `HasHardware`. Textes affichés inchangés (`FfbMode.DirectInput` reste le nom du mode).
- `ControlsService` (Host) : `new(..., native ? DirectInputWheelService.Create : null, ...)` ; `_feedback.Hardware is IControlBackend native` (~l.394) ; `InputStatus` : `(_feedback.Hardware as DirectInputWheelService)?.InputIssue`. La référence `Host → Controls.DirectInput` reste (plan 23).
- Aucune allocation nouvelle par `Tick` ; aucun verrou ajouté.
