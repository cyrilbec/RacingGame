# Chantier « frontière moteur » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-11-29)

- **Symptôme** : rien ne casse aujourd'hui. Le besoin est d'anticiper un changement de moteur 3D (Unreal ou Unity, pas encore choisi). Le client Godot (61 fichiers, ~9 800 lignes) mélange logique pure et API Godot. `RacingGameRoot` et `ControlsHost` recomposent la session eux-mêmes : un autre moteur devrait tout réécrire.
- **Réussi si** : client Godot mince, c'est-à-dire que la logique pure passe dans des projets .NET sans Godot, testés en headless, et que le client ne fait plus qu'afficher et convertir. Mesure : `ArchitectureScenarios` interdit au client de composer la session et d'utiliser `ConfigFile` ; l'empreinte du solveur reste identique ; les analyseurs AOT ne donnent aucun avertissement. Essai en jeu : comportement identique (conduite, vues, menus, réglages conservés, FFB).
- **Priorité** : évolutivité maximale (chantier long accepté).
- **Hors périmètre** : solveur `RacingGame.Physics` (code et empreinte) ; écriture d'un client Unreal ou Unity ; export C (`UnmanagedCallersOnly`) et publication NativeAOT effective.

## Faits établis (2026-11-29, Explore Haiku et lectures ciblées)

- Le cœur est déjà sans Godot : Physics, Session, AI, ForceFeedback, Controls, Controls.DirectInput, Audio, Audio.Fmod. Le framework est `net10.0`, C# 14 (`src/Directory.Build.props`).
- Les données sont neutres : `vehicle.json` (seul `visual.scene` pointe un `.tscn`), `stage.json`/`route.json`/`obstacles.json`, `terrain.bin` (RST1, collision lue par `ImportedTrack.Read`), `rubber.bin`, `water.bin`, rejeux `RGRP` v3, profils JSON (`ProfileStore`, `VehicleSettingsStore`).
- Propres à Godot : `ConfigFile` (`SimulationConfiguration`, `WeatherMenuSettings`, `RubberLevelSettings`) ; chemins `res://`/`user://` dans 14 fichiers du client ; 6 `.gdshader` et 3 shaders en ligne ; scènes `.tscn` ; handle de fenêtre lu par `DisplayServer.WindowGetNativeHandle` (`ControlsHost.cs` ~115) pour `SetCooperativeLevel` de DirectInput.
- JSON par réflexion (incompatible NativeAOT) : `VehicleConfigLoader` (3 appels), `SurfaceCatalog`, `StagePackage`, `ProfileStore`, `VehicleSettingsStore`. Aucun `JsonSerializerContext`.
- `CoordinateConverter` (client) : ISO → Godot `(x, y, z) → (-y, z, -x)`, rotation `C⁻¹ R C`. `ArchitectureScenarios.VerifyCoordinateConversions` (regex `HandSwap`) le surveille.
- Aucune frontière C, IPC ni mémoire partagée aujourd'hui.

## Options (étape C)

| Option | Décision |
|---|---|
| 1. Extraire la logique pure du client, abstraire les fichiers et la fenêtre, réglages en JSON | Incluse dans l'option 2 |
| **2. Option 1 + façade `GameHost` (composition, Start/Tick/Stop) + `FrameView` en structures simples + préréglages de repère + compatibilité AOT** | **Retenue** (priorité évolutivité) |
| 3. Simulation dans un processus séparé, rendu par mémoire partagée (comme les interfaces de télémétrie de rFactor 2 et d'Assetto Corsa) | Écartée pour l'instant : l'exigence de DirectInput (fenêtre du même processus) n'est pas vérifiée et le volume de données est important (gomme, eau, traces). Reste possible : la `FrameView` servira de format de mémoire partagée. |

## Intégration Unreal visée (après ce plan)

`RacingGame.Host` est compilé en NativeAOT (`NativeLib=Shared`). Une API C exportée (`rg_host_create/start/tick/send_action/stop`) est appelée par un `UGameInstanceSubsystem` C++. La DLL garde ses threads (simulation, FFB, DirectInput). Unreal fournit le HWND (`GameViewport->GetWindow()->GetNativeWindow()->GetOSWindowHandle()`). À chaque `Tick`, `FrameView` est remplie par l'hôte, déjà dans le repère Unreal (cm). Les données variables passent en pointeur + longueur. Shaders, HUD (UMG) et audio (plugin FMOD Unreal ou FMOD .NET) sont réécrits côté moteur. La même bibliothèque C sert Unity par P/Invoke.

## Pré-mortem

- Empreinte changée par la recomposition → interdiction de `--update-fingerprints` ; la revue le vérifie.
- Analyse JSON modifiée par la génération de code (casse, commentaires, énumérations) → empreinte de configuration par manifeste enregistrée avant la bascule (prompt 03).
- Préférences perdues (`.cfg` → JSON) → migration testée et essai en jeu (prompt 06).
- Ressenti caméra changé → valeurs de référence relevées sur le code actuel (prompt 07) et essai en jeu.
- `Tick` qui alloue → 0 octet par `Tick` vérifié (prompt 10).
- Abstraction façonnée sur Godot → préréglages Unreal et Unity testés dès le prompt 04 ; `FrameView` sans type Godot.
- Avertissements AOT qui reviennent → `WarningsAsErrors` et contrôle du `.csproj` dans `ArchitectureScenarios`.
- NativeAOT et la règle « aucun paquet NuGet » : le compilateur ILCompiler est un pack du SDK, pas une `PackageReference` ; la règle sera précisée si la publication AOT entre dans un plan ultérieur.

## Décisions

- 2026-11-29 : `Host` ne référence ni `Audio.Fmod` ni `Controls.DirectInput` : les backends sont injectés par fabrique (`HostOptions`). Le futur projet natif et le client Godot les fournissent. Le headless n'y touche pas.
- 2026-11-29 : le plan démarre après le merge du plan 14 (dégâts) dans `main`. Le plan 14 change `fingerprints/solver.json`, `VehicleConfigLoader`, la signature de `SessionComposer` (`DamageMode`), `VehiclePresentation.Damage`, et ajoute au client le rendu, l'audio et le tableau de bord des dégâts (prompt 08). Démarrer avant mettrait les empreintes JSON et l'inventaire du prompt 01 à faux. Avant `/launch-plan`, `git rebase main` sur `feature/frontiere-moteur` (docs seulement, sans conflit). Le plan 14 n'a pas à changer : son réglage de mode passe par `VehicleUserSettings` (JSON), et `damageWarning` et la force audio sont déjà calculés hors du client. Ajouts au plan 19 : `DamageView` dans `FrameView` v1, mode de dégâts lu par `GameHost.Create`, types de dégâts dans le contexte JSON, section dégâts visuels du guide de portage.
- 2026-11-29 : contrôle AOT par les analyseurs (`IsAotCompatible`), sans publication NativeAOT (pas d'éditeur de liens C++ requis).
