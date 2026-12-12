# Chantier « affinite-threads » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt. Fiche d'origine (statut décidé, C1) : [../archives/etudes/cadrage-affinite-threads.md](../archives/etudes/cadrage-affinite-threads.md). Elle n'est pas recopiée ici.

## Faits établis (2026-12-12)

- La suite headless se lance en `-c Release` (`docs/regles-agents.md`, « Validation » ; `tools/headless-proof.ps1`). Une méthode `[Conditional("DEBUG")]` n'y serait jamais active : le critère « actives dans la suite headless » ne tient pas avec `DEBUG` seul.
- `src/Directory.Build.props` force `Optimize` partout ; les configurations ne diffèrent que par les symboles.
- Builds livrés : DLL NativeAOT (`tools/native/publish-host.ps1`, `PublishAot` dans `RacingGame.Host.Native.csproj`) et export Godot (`ExportRelease`).
- `RacingGame.Session` est référencé (directement ou transitivement) par tous les projets qui démarrent un thread : `Controls`, `Controls.DirectInput`, `Audio.Fmod` (`using RacingGame.Session` déjà présent), `Host`. `RacingGame.Physics` (solveur) n'est pas touché.
- Threads créés : `RealtimePhysicsLoop.PhysicsLoop`, `OpponentWorkers.WorkerLoop`, `ForceFeedbackRuntime.RunWithoutNativeDevice`, `DirectInputWheelService.Run` et `.DiscoverDevices`, `BackgroundWorker.Loop` (Host, publieurs `Scatter` et `Verge`), `LinkEndpoint` (`Task.Run`), rappel DSP `FmodCoreAudioBackend.ProcessDsp`.
- `ThreadAffinity` n'existe pas encore (seul `SetThreadAffinityMask`, P/Invoke d'épinglage de cœur, sans rapport).

## Décisions

- « Release » de la fiche = **build livré**. Symbole `RG_THREAD_CHECKS` défini partout sauf en build livré (`ExportRelease` ou `-p:RgShippingBuild=true`, passé par `publish-host.ps1`). La suite headless (`-c Release` de développement) a donc les assertions ; la DLL native et l'export n'en ont pas. Interprétation retenue faute de mieux, signalée à l'utilisateur.
- Un thread sans rôle déclaré passe toutes les assertions : les scénarios headless pilotent les composants directement depuis leurs threads de lanceur. Seuls les threads réels déclarent un rôle ; l'erreur détectée est « rôle déclaré A appelle un point réservé à B ».
- Rôle de `GameHost` : `Enter(Main)` dans `GameHost.Start`, `Exit` dans `GameHost.DisposeCore`, pour qu'un thread de lanceur headless redevienne neutre.
- Lien : la tâche de lecture n'a pas de rôle (continuations sur le pool) ; on affirme seulement le côté thread principal (`LinkEndpoint.Update`, `TryRead`, `Send`).
- Rappel DSP : une exception y ferait planter le mélangeur ; l'assertion y enregistre la violation (`ThreadAffinity.Record`) et `GameHost.Tick` la relève.
- Un point atteint légitimement par un second rôle (mode hors ligne, rejeu, FFB matériel tenu par le worker DirectInput) voit ses rôles élargis, avec la raison dans « Acquis », plutôt que l'assertion retirée.
- Dépendance souple au plan « hôte modulaire » (fiche A) : si `IHostFeature` existe à l'exécution du prompt 04, l'assertion `Main` va aussi dans la boucle des modules. Le plan ne l'attend pas.
- Pré-mortem → couverture : scénario négatif par rôle (prompt 02) ; `Conditional` et banc livré (prompt 06) ; DSP et DirectInput non exercés en headless → limite déclarée, essai en jeu ; rôle `SimulationOrWorker` pour le code des grappes.
- Question ouverte de la fiche (analyseur ciblé sur l'API Godot) : non traitée, à décider sur constat après ce plan.
