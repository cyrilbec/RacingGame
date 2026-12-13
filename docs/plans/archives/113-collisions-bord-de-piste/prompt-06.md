# Prompt 06 — Manifestes Daytona et Long Beach

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-generateur.md](contrat-generateur.md).

- Objectif : produire `content/stages/daytona/trackside_physics.json` et `content/stages/long_beach/trackside_physics.json`, lots `tools/content/trackside/lots/{daytona,long_beach}_physics.json`, tous deux `--families mobile`. Un circuit sans aucun candidat retenu ne reçoit pas de manifeste (le noter dans l'Acquis).
- Fichiers de départ : `tools/content/trackside/build_physics_pilot.py` (options listées dans l'Acquis du prompt 04), `lots/sebring_physics.json` (modèle de format).
- Lots : `schemaVersion`, `stage`, `profiles` copiés du contrat, `corrections` vide ; ajouter un `exclude` motivé seulement pour un candidat manifestement faux (rapport ou position hors piste à plus de 30 m du parcours).
- Contrôle : le manifeste se charge sans diagnostic (`TireBarrierManifest`), comptes du rapport proches de l'Acquis du prompt 01 (écart expliqué).
- Ne pas modifier `BordDePisteScenarios.cs` ni ses seuils.
- Scénarios d'itération : `RG_ONLY=bord de piste|mobiles bord de piste|barrières pneus`.
- Critère de sortie : manifestes commités, scénarios verts ; Acquis : nombre de mobiles par circuit.
