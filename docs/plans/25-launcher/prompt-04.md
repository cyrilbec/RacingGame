# Prompt 04 — Scénarios « lien : », « entrées : », « contrôles : » et surfaces vides

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-lien.md](contrat-lien.md), [contrat-entrees.md](contrat-entrees.md), [contrat-controles.md](contrat-controles.md).

- Objectif et périmètre : tests d'abord, comme le prompt 03. Déclarer les types publics des trois contrats (`LauncherLink`, `LinkMessage`, `LinkMessageType`, `HostPauseState`, `HostWindow`, `HostControls` et ses types, `HostFfbPoint` ; dans `Controls.DirectInput` : `WindowFocus`, `KeyboardPoller`, `WindowsKeyTable`), corps `throw new NotImplementedException()`, énumérations complètes ; `HostEventKind.QuitRequested = 4`, `HostOptions.LinkName`. Écrire `LinkScenarios.cs`, `InputScenarios.cs`, `ControlsHostScenarios.cs` dans `src/RacingGame.Physics.Headless/`, enregistrés dans `Program.cs`, d'après les tableaux des trois contrats.
  - `entrées : table des touches` analyse `tools/native/bench/rg_win_keys.h` (paires `{ rg, vk }`) au moment du scénario.
  - `entrées : surface` vérifie l'absence des membres par réflexion : il échoue tant que le prompt 09 n'est pas fait, c'est attendu.
  - `contrôles :` utilisent `SimulatedControlBackend` (aucun matériel) et des dossiers temporaires (`RACINGGAME_USERDATA`).
  - `lien :` : tubes au nom unique par scénario (pid + compteur) ; délais de 2 s au plus.
  - `tools/rg-only-map.txt` : `src/RacingGame.Host/Link/**` → `lien :|frontière|architecture` ; `src/RacingGame.Host/Controls/**` → `contrôles :|frontière|architecture` ; `src/RacingGame.Controls.DirectInput/**` ajoute `entrées :`.
- Fichiers de départ : `src/RacingGame.Physics.Headless/Program.cs`, `GameHostScenarios.cs` (modèle d'hôte headless), `RealtimeLoopScenarios.cs` (~67, pause), `src/RacingGame.Host/HostEvents.cs` (~38), `HostOptions.cs`, `src/RacingGame.Controls/SimulatedControlBackend.cs`.
- Scénarios d'itération : `RG_ONLY=lien|entrées|contrôles|frontière|architecture`.
- Critère de sortie : build vert ; nouveaux scénarios rouges seulement par `NotImplementedException` (ou membre encore présent pour `entrées : surface`) ; empreinte inchangée.
