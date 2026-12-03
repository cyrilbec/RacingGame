# Chantier « client Unreal » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-03)

- **Besoin** : préparer un passage progressif à Unreal Engine 5 pour le rendu, sans abandonner Godot, qui reste le client principal. Origine : la question « améliorer grandement le rendu d'Imola et de Sebring », puis « Unreal est-il à envisager ? ».
- **Réussi si** :
  - la DLL NativeAOT de l'hôte donne la même empreinte du solveur (FNV-1a sur 20 000 pas) que le même code en JIT ;
  - le banc C++ fait rouler la Porsche 992 Cup sur Imola au Moza, avec retour de force et son moteur ;
  - dans Unreal (`-game`), la même voiture roule sur Imola, posée sur la piste (test d'alignement ≤ 0,10 m), avec la caméra poursuite et la vitesse affichées ;
  - Godot inchangé : `verify-quick` complet passe, empreintes non régénérées, aucun fichier de `src/RacingGame.Client` modifié.
- **Essai en jeu (finalisation)** : un tour d'Imola dans Unreal au Moza (retour de force, son, poste de pilotage du bon côté, roues qui tournent dans le bon sens), puis le même tour dans Godot.
- **Priorité** : Godot intact, puis durée du chantier ; le rendu Unreal n'est pas travaillé ici.
- **Hors périmètre** : matériaux AC et shaders, HUD complet, pluie et météo, adversaires, rejeu dans Unreal, écran des contrôles dans Unreal, fin du cliquet `frontiere-acces.txt` (les 16 accès restent, plan ultérieur), plugin FMOD Unreal.

## Faits établis

- Seul `RacingGame.Client` dépend de Godot (12 000 lignes sur environ 65 000). Tous les autres projets déclarent `IsAotCompatible` et traitent les avertissements IL en erreurs (`ArchitectureScenarios.cs` ~l.232-249).
- Interop : `DllImport` partout, aucune interop COM. DirectInput passe par des vtables manuelles (`DirectInputDevices.cs`), donc compatible NativeAOT. Point à surveiller : `Marshal.GetFunctionPointerForDelegate` (rappel d'énumération, `DirectInputDevices.cs` ~l.39 et ~l.192).
- JSON entièrement source-généré hors headless ; aucune réflexion (`Activator`, `Type.GetType`) hors headless.
- `GameHost` : `Create`, `Compose`, `Start`, `Tick(double, ref FrameView)` sans allocation, `Dispose` ; tous les appels viennent du thread du moteur. `FrameView` : struct `Pack = 4`, `InlineArray`, version 4. `HostEvents` : file fixe, `HostEvent` blittable. `SessionInfo` : records, chaînes, listes, `Task<OverlayMeshInfo>`, donc à mettre à plat.
- `ControlsService` est dans `RacingGame.Host` ; le client Godot le crée (`ControlsHost._Ready`) avec le HWND, `IsKeyDown` (codes `Godot.Key`), le dossier `user://` et l'appelle par `Update(delta)` à chaque image. `HostOptions.Controls` le reçoit.
- Dossier utilisateur Godot : `user://` = `%APPDATA%/Godot/app_userdata/RacingGame` (`config/name="RacingGame"`, pas de dossier personnalisé). Les profils de contrôles et réglages FFB y vivent.
- Le client Godot injecte FMOD par `AudioBackendContextFactory = context => new FmodCoreAudioBackend(...)`. `RacingGame.Host` ne référence pas `Audio.Fmod` (règle).
- `EngineCoordinates` porte le préréglage `Unreal` : `(x, −y, z) × 100`. Avec la conversion Godot `(x, y, z) → (−y, z, −x)`, un point glTF `(xg, yg, zg)` doit finir dans Unreal en `100 · (−zg, xg, yg)`.
- `SessionComposer.Compose` et `PhysicsSession.Advance()` sont publics : un pas synchrone sans boucle temps réel est possible.
- Outillage absent au 2026-12-03 : ni Visual Studio C++ (pas de `vswhere`), ni Unreal. SDK .NET 10.0.404.
- `main` local avait 4 commits de retard : la branche part de `racinggame-github/main` (`6239659`).

## Options

| Option | Verdict |
|---|---|
| DLL NativeAOT dans le processus Unreal, API C (guide `portage-moteur.md`) | **Retenue** : un seul binaire natif, pas de runtime .NET à livrer, HWND du processus pour DirectInput exclusif |
| Simulation dans un processus séparé, `FrameView` en mémoire partagée | Écartée : le retour de force DirectInput exclusif exige une fenêtre du processus appelant ; deux processus à synchroniser |
| CoreCLR chargé dans Unreal (hostfxr, UnrealSharp) | Écartée : runtime à livrer, rien de plus que NativeAOT pour ce besoin |
| Fin complète du cliquet (HostControls, écran des contrôles Godot réécrit) | Reportée (choix de l'utilisateur) : réglages partagés par le dossier utilisateur |

## Décisions

- 2026-12-03 (utilisateur) : périmètre « voiture sur Imola » ; réglages partagés avec Godot ; outillage installé au fil du plan (Visual Studio au prompt 05, Unreal au prompt 07) ; projet Unreal en texte seul, contenu importé par outil et ignoré par git.
- 2026-12-03 : nouveau projet `RacingGame.Host.Native` (racine de composition native, comme le client Godot l'est pour Godot) : il référence `Host`, `Audio.Fmod`, `Controls`, `Controls.DirectInput`. Le client Godot ne l'utilise pas.
- 2026-12-03 : `IlcInstructionSet=native` pour que le code AOT utilise les mêmes extensions vectorielles que le JIT de la machine (empreinte au bit près). Le pack ILCompiler vient du SDK (pas de `PackageReference`), compatible avec la règle « aucun paquet NuGet ».
- 2026-12-03 : en-tête C de `FrameView` généré par le headless (`--write-native-header`) et vérifié à jour par un scénario, pour que C++ et C# ne divergent jamais.
- 2026-12-03 : codes clavier de l'API C = codes `Godot.Key`, pour partager les profils de touches avec Godot.
- 2026-12-03 : la voiture Unreal est construite à l'exécution depuis un manifeste JSON de nœuds écrit à l'import (pas de Blueprint binaire), pour garder le dépôt en texte seul.

## Pré-mortem

| Cause d'échec plausible | Parade |
|---|---|
| Exception .NET qui traverse un export et fait tomber Unreal | Chaque export attrape tout, rend un code < 0 et `rg_last_error` ; scénario d'erreur (prompt 02) |
| Code AOT différent du JIT au bit près | Empreinte du solveur comparée (prompts 04, 06) ; `IlcInstructionSet=native` |
| DirectInput ou retour de force muet dans une DLL | Banc C++ avec sa propre fenêtre Win32, essai matériel dès le prompt 06 |
| `GetFunctionPointerForDelegate` refusé en AOT | Avertissement IL en erreur à la publication (prompt 05) ; remplacer par `UnmanagedCallersOnly` |
| Piste ou voiture décalée, tournée ou en miroir dans Unreal | Formule glTF → Unreal dans le contrat ; test d'alignement (prompt 09) ; essai : côté du pilote, sens des roues |
| Godot modifié par erreur | Règle commune ; `verify-quick` complet en finalisation |
| Outillage absent | Prompts 05 et 07 : vérification d'abord, `Bloqué (outillage : …)` avec la marche à suivre |
| Agent incapable de voir Unreal | Tests d'automatisation Unreal en ligne de commande (`-nullrhi`) ; rendu jugé à l'essai en jeu |

## Suite (plans ultérieurs)

- HostControls et cliquet à zéro ; écran des contrôles dans Unreal.
- Matériaux de piste (contrat de rendu de `portage-moteur.md` §2), HUD UMG, pluie, adversaires, rejeu.
- Comparaison de rendu Godot / Unreal sur les vues du plan 37.
