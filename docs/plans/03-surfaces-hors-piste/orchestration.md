# Orchestration (orchestrateur seulement)

## Prérequis bloquant

Le chantier **« gomme sur la piste »** ([gomme-piste.md](../02-gomme-piste/index.md)) doit être **entièrement réalisé et validé** avant le lancement du prompt 01. Il enchaîne lui-même sur ce plan (section « Suite : chantier surfaces hors piste » de gomme-piste.md). La branche `feature/surfaces-hors-piste` part alors de `feature/gomme-piste`, ou de `main` si gomme-piste y a déjà été fusionné. Le prompt prompt 08 étend sa grille (`RubberGrid`), son état de session (`TrackRubberState`), sa formule d'adhérence et son rendu. prompt 01 doit aussi préserver le calcul de la pluie utilisé par `GripFactor` après l'ajout de `SurfaceType.Curb`.

Avant de commencer, l'orchestrateur vérifie que `src/RacingGame.Physics/Track/RubberGrid.cs` et `TrackRubberState.cs` existent sur la branche de départ. Sinon, il s'arrête et le signale.

- Branche de travail `feature/surfaces-hors-piste`, créée depuis `feature/gomme-piste` validée, ou depuis `main` si gomme-piste y est déjà fusionné.
- prompt 01 est seul dans sa vague, car il change un enum utilisé par la télémétrie, l'audio et la session. Il doit compiler tout le dépôt.
- Les prompts d'une même vague tournent en parallèle, chacun dans son worktree (`isolation: "worktree"`), et committent sur leur propre branche. L'orchestrateur fusionne entre deux vagues. prompt 02 et prompt 03 touchent tous deux `ComputeTireForces`. prompt 02 écrit dans un nouveau fichier `VehicleSimulator.Soil.cs`, prompt 03 dans `VehicleSimulator.TireContamination.cs`, et chacun ne modifie `VehicleSimulator.Tires.cs` qu'à un point d'appel. Un conflit sur ces points d'appel se résout en gardant les deux.
- Un agent qui échoue deux fois sur le même point s'arrête et rend compte. L'orchestrateur relance alors le prompt avec sonnet si c'était un prompt haiku.
