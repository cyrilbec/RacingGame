# Prompt 05 — Manifestes Sebring et Road Atlanta

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-generateur.md](contrat-generateur.md).

- Objectif : produire `content/stages/sebring/trackside_physics.json` (lot complet, sans `--families`, panneaux de `dressing.json` compris) et `content/stages/road_atlanta/trackside_physics.json` (lot `tools/content/trackside/lots/road_atlanta_physics.json`, `--families mobile`).
- Fichiers de départ : `tools/content/trackside/build_physics_pilot.py` (options listées dans l'Acquis du prompt 04), `lots/sebring_physics.json`.
- Lot Road Atlanta : `schemaVersion`, `stage`, `profiles` copiés du contrat, `corrections` vide ; ajouter un `exclude` motivé seulement pour un candidat manifestement faux (rapport ou position hors piste à plus de 30 m du parcours).
- Contrôle : le manifeste se charge sans diagnostic (`TireBarrierManifest`), comptes du rapport proches de l'Acquis du prompt 01 (écart expliqué).
- Ne pas modifier `BordDePisteScenarios.cs` ni ses seuils.
- Scénarios d'itération : `RG_ONLY=bord de piste|mobiles bord de piste|barrières pneus`.
- Critère de sortie : deux manifestes commités, scénarios verts ; Acquis : nombre de mobiles par circuit.
