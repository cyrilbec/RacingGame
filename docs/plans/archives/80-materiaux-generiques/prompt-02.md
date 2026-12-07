# Prompt 02 — Hôte : types, lecture v2, migration du contenu

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-vocabulaire.md](contrat-vocabulaire.md), [contrat-correspondance.md](contrat-correspondance.md).

- Objectif : types et énumérations dans le contrat ; lecture de `materials_look.json` v2 (`src/RacingGame.Frontend/Scene/StageSceneDescription.cs` l.54-88, `StageRoles.cs`, `StageValues.cs`) ; v1 refusée avec un message qui cite l'outil de migration ; `tools/content/migrate_materials_look.py` (v1 → v2) passé sur les 5 spéciales ; générateur de `tools/unreal/rg_vocab.py` (comme `rg_frame_view.h`) ; `RG_API_VERSION` 20 ; `.claude/skills/import-circuit/finition.md` écrit en v2 (« un nouvel effet = un nouveau type du contrat »).
- Ne pas modifier les scénarios du prompt 01.
- Scénarios d'itération : `RG_ONLY=vocabulaire : équivalence|description|frontière rôles` ; build de la solution.
- Critère de sortie : « vocabulaire : équivalence » vert ; anciennes clés absentes de la description.
