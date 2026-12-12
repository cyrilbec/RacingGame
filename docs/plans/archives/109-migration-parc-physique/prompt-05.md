# Prompt 05 — Migrer l’IndyCar

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parc.md](contrat-parc.md), [C3](../../etudes/migration-physique/contrat-vertical-aero.md), [C5](../../etudes/migration-physique/contrat-phenomenes.md), [C6](../../etudes/migration-physique/contrat-calibrage.md).

- Relever d’abord les points durs pushrod et basculeur de `content/vehicles/indycar_2026_road` (seule voiture sans bloc `kinematics`) depuis la source retenue par la décision, avec leur incertitude dans la fiche. Calibrer puis qualifier la voiture selon le contrat et sa fiche SPECIFICATIONS. Couvrir les trois montes et mesurer l’assiette dynamique avec la charge aéro, le talonnage et la réponse en pompage.
- Cibler les scénarios de réglage IndyCar, les comparaisons de montes, le contact, l’aéro et le coût. Garder intacts les seuils et scénarios du Prompt 01. Essai à Road Atlanta sous charge et sur relief.
- Mode chantier : créer `src/RacingGame.Physics.Headless/fingerprints/chantier-calibrage.marker` s’il est absent. Mettre à jour `src/RacingGame.Physics.Headless/targets/<id>.json` de chaque voiture calibrée (le créer selon `targets.schema.json` s’il manque) avec les cibles sourcées, confiance `estimate` pour une estimation ; ne jamais aligner une cible sur la mesure courante. Donner une issue à chaque `ECART` de ces voitures (atteint, rattaché à une cible, réexprimé, supprimé) et la consigner dans la fiche de la voiture.
- Sortie : bascule autorisée par les preuves et validation en jeu, ou écart documenté.
