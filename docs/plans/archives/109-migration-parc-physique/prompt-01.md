# Prompt 01 — Écrire les scénarios de couverture

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parc.md](contrat-parc.md), [C1](../../etudes/migration-physique/contrat-chargement.md), [C3](../../etudes/migration-physique/contrat-vertical-aero.md), [C4](../../etudes/migration-physique/contrat-tangent-ffb.md), [C5](../../etudes/migration-physique/contrat-phenomenes.md), [C6](../../etudes/migration-physique/contrat-calibrage.md).

- Inventorier les scénarios existants et écrire les cas manquants de la matrice. Employer les valeurs et tolérances des contrats approuvés. Ajouter les fixtures analytiques pour les trains, montes et terrains absents. Préparer les contrôles d’identité des caches et de compatibilité.
- Points de départ : `src/RacingGame.Physics.Headless/Program.cs` (~390–403, ~600–622, ~775–823, ~925–933), `content/surfaces`, `tools/content/validate_vehicle_schema.py`.
- Sortie : fichiers intouchables, libellés RG_ONLY, premiers échecs attendus et cartographie à reprendre par les prompts 02 à 08.
