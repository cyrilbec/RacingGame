# Contrat — clavier et focus lus par l'hôte

Lu par les prompts 04, 09, 21, 22. Les moteurs ne transmettent plus ni touches ni focus : l'hôte les lit lui-même à partir de la fenêtre du jeu (`HostOptions.WindowHandle`, toujours fournie par le client).

## Espace des codes

- Les codes de touche restent ceux de Godot (`Key` de Godot 4 ; Échap = 4194305 = `HostOptions.GodotEscapeKeyCode` ~56 ; lettres = ASCII majuscule). C'est l'espace déjà stocké dans les profils (`DigitalBinding.Code`) et décrit par `rg_keys.h` : aucune migration de profil.
- Traduction en codes virtuels Windows : table portée en C# depuis `tools/native/bench/rg_win_keys.h` (`rg_win_key_table`, paires `{ rg, vk }`) : `WindowsKeyTable.Pairs` (`ReadOnlySpan<(int Godot, int Vk)>`), mêmes paires dans le même ordre.

## Lecteur (`KeyboardPoller`, `Controls.DirectInput`)

```csharp
public sealed class KeyboardPoller
{   public KeyboardPoller(nint window);                          // GetAsyncKeyState, WindowFocus.IsForeground
    internal KeyboardPoller(nint window, Func<int, bool> vkDown, Func<bool> foreground);   // essais headless
    public bool IsForeground { get; }                            // relu à chaque Poll
    public bool IsKeyDown(int godotKey);                         // faux hors premier plan ou code absent de la table
    public int Poll(Span<int> pressed); }                        // fronts montants depuis le Poll précédent (codes Godot) ; 0 hors premier plan
```

- `Poll` lit chaque VK de la table une fois (tableau d'état préalloué, aucune allocation) ; un passage hors premier plan remet l'état à « relâché » (pas de front au retour pour une touche restée enfoncée).
- `InternalsVisibleTo` vers `Physics.Headless` seulement (règle existante).

## Hôte

- `GameHost.Tick` (thread principal) : `Poll` ; changement de `IsForeground` → `ControlsService.SetFocused` ; chaque front → `ControlsService.NotifyKeyPress` ; Échap et Maj+Échap traités par la pause (contrat-lien.md) avant la remise aux liaisons. `IsKeyDown` des liaisons = `KeyboardPoller.IsKeyDown`.
- `WindowHandle` nul (headless, essais) : aucun clavier, focus toujours vrai (comportement actuel sans fenêtre).
- Membres retirés de la surface publique de `HostOptions` : `KeyboardElements` (~80), `DefaultKeyboard` (~94), `IsKeyDown` (~96), `EscapeKeyCode` (~97). L'hôte compose lui-même : éléments clavier = codes de la table, libellés de `rg_keys.h` (`NativeKeys` ~8-10, mutualisé dans `Host`) ; clavier par défaut = valeurs de `Client/Controls/DefaultKeyboardKeys.cs` (~9-11) déplacées dans `Host`.
- `ControlsService.NotifyKeyPress` et `SetFocused` deviennent internes (appelés par l'hôte seulement).
- Launcher : `HostControls.Open` crée son propre `KeyboardPoller` sur la fenêtre du launcher (capture d'une liaison clavier, contrat-controles.md).

## Côté moteurs (Godot : prompt 09 ; Unreal : prompts 21 et 22)

- Godot : suppression de `Controls/DefaultKeyboardKeys.cs`, de la partie clavier et focus de `Controls/ControlsHost.cs` (`_Input` ~91-95, `IsKeyDown` ~64, focus ~74-75 et ~99-100) ; seule reste la remise de `DisplayServer.WindowGetNativeHandle` à `HostOptions.WindowHandle`. `RacingGameRoot._UnhandledKeyInput` (~227) ne traite plus Échap ; jusqu'au prompt 20, `ControlsScreen` s'ouvre par F1 (provisoire, retiré au prompt 20).
- Hôte natif (prompt 09) : `is_key_down`, `rg_host_notify_key` et `rg_host_set_focused` restent dans l'API 1 mais sont ignorés ; retirés au prompt 21.
- Unreal : suppression de `RacingKeyboard.cpp/.h` et des appels à `rg_host_notify_key`, `rg_host_set_focused` ; `is_key_down` retiré de `rg_host_options` (contrat-natif.md).

## Scénarios (préfixe « entrées : »)

| Nom | Vert au prompt | Vérifie |
|---|---|---|
| `table des touches` | 09 | `WindowsKeyTable.Pairs` égale aux paires lues dans `tools/native/bench/rg_win_keys.h` (analyse du fichier) ; codes Godot uniques ; Échap présent |
| `fronts` | 09 | `KeyboardPoller` interne : appui → un front ; maintenu → aucun ; relâché puis appui → un front ; hors premier plan → 0 et `IsKeyDown` faux ; retour au premier plan touche maintenue → aucun front |
| `hôte sans fenêtre` | 09 | `WindowHandle` = 0 : focus vrai, aucun front, 0 octet par `Tick` |
| `surface` | 09 | `HostOptions` n'expose plus `KeyboardElements`, `DefaultKeyboard`, `IsKeyDown`, `EscapeKeyCode` (réflexion) |
