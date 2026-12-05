# Chantier « unreal-rejeux-hors-ligne » — index

Orchestrateur : Haiku, thinking low

Objectif : rendre un rejeu image par image dans Unreal, en qualité cinéma (Lumen poussé) ou path tracer, avec caméras TV, poursuite et embarquée, puis l'assembler en vidéo.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 55-unreal-rejeux-hors-ligne

## Règles communes

- Prérequis : plans 49 et 50 fusionnés (API version 4) ; si le prompt 02 s'applique, l'API passe en version 5. Une seule instance d'Unreal à la fois.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : `RG_ONLY` aux prompts 01 et 02 ; `build.ps1`, `test.ps1` et les rendus du prompt ensuite ; suite complète et `verify-quick.ps1 -Client all` au prompt 06.
- Rien sous `Content/` n'est commité ; images et vidéos hors du dépôt (`captures/` ignoré ou dossier temporaire).
- Un PNG ne s'ouvre que pour un « contrôle à l'œil ».

## Contrats figés

- [contrat-rejeu.md](contrat-rejeu.md) : mesure, mode hors ligne, caméras, tâche de rendu, script.

## Acquis
- Prompt 01 : « natif : rejeu à pas fixe » (`NativeHostScenarios.Replay.cs`) : rejeu non déterministe (image 2 : 0,009877 m ; max 213 m). Prompt 02 requis, API v12 (prochaine libre), champ `RgHostOptions.OfflineStep` (sa présence active la vérification stricte).
- Prompt 02 : `offline_step` (API v12, `rg_host_options` 112 o ; prochaine libre v13), `RealtimePhysicsLoop.StartOffline` / `AdvanceOffline`, Unreal `-rgofflinestep` ; « natif : rejeu à pas fixe » : 0/1200 image différente.
- Prompt 02 : `-rgofflinestep` pas encore essayé dans Unreal avec un rejeu ; check_docs : 17 « symbole absent » à examiner en finalisation.
- Prompt 03 : `URacingReplayCameras` (`SetPlan`, `Update`), `RacingReplayCameras::{FCut, EKind, CameraAt}`, `-rgreplaycams=1`, journal `RG_REPLAYCAM` ; `-rgofflinestep` essayé dans Unreal.
- Prompt 03 : Pour le prompt 04 : masquer HUD et messages moteur à l'écran ; postes TV sans détection d'obstacle (grillage à 250 m).
- Prompt 04 : `ARacingReplayRenderer`, `-rgreplayrender=`, modes `cinema` et `pathtracer` ; **non testé** (compilation seule, consigne utilisateur) : aucun rendu essayé, validation utilisateur à la fin.
- Prompt 05 : `tools/unreal/render-replay.ps1` (plus `-Vehicle`, `-Stage`, `-Duration`) ; **non exécuté** (consigne utilisateur).
- Prompt 06 : documentation seule (`docs/replay.md`, « Rendu en images dans Unreal ») ; **non testé** (consigne utilisateur) : ni suite headless, ni `verify-quick.ps1`, ni check_docs, ni rendu 4K.

## Prompts

- [Prompt 01 — Mesure : rejeu à pas fixe](prompt-01.md) — Fait
- [Prompt 02 — Mode hors ligne à pas fixe (si la mesure échoue)](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Caméras de rejeu](prompt-03.md) — Fait — essai en jeu
- [Prompt 04 — Rendu image par image](prompt-04.md) — Fait — dépend de 02, 03
- [Prompt 05 — Script de rendu et vidéo](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Finalisation](prompt-06.md) — Fait — dépend de 05
