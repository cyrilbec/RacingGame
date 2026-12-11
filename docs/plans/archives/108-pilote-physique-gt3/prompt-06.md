# Prompt 06 — Calibrer et qualifier le pilote

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-pilote.md](contrat-pilote.md), [C2](../../etudes/migration-physique/contrat-etat-cadence.md), [C4](../../etudes/migration-physique/contrat-tangent-ffb.md), [C6](../../etudes/migration-physique/contrat-calibrage.md).

- Préparer la variante GT3 R et son A/B reproductible. Ajuster dans l’ordre du contrat de calibrage, avec les bancs du Prompt 09. Enregistrer sources, incertitudes, données réservées et résultat de chaque passe dans la fiche de la voiture et le dossier d’étude.
- Points de départ : `content/vehicles/2024_porsche_992_gt3_r`, `src/RacingGame.Physics.Headless/Program.cs` (~744, ~925–933, ~966–968), `Bench/RealtimeBench.cs`.
- Mode chantier : créer `src/RacingGame.Physics.Headless/fingerprints/chantier-calibrage.marker` s’il est absent. Mettre à jour `src/RacingGame.Physics.Headless/targets/<id>.json` de chaque voiture calibrée (le créer selon `targets.schema.json` s’il manque) avec les cibles sourcées, confiance `estimate` pour une estimation ; ne jamais aligner une cible sur la mesure courante. Donner une issue à chaque `ECART` de ces voitures (atteint, rattaché à une cible, réexprimé, supprimé) et la consigner dans la fiche de la voiture.
- Garder intacts les scénarios et seuils du Prompt 01. Vérifier compatibilité, les deux fréquences et grilles mixtes, le coût à 31 adversaires et le reset. Appliquer la politique de cadence du peloton fixée par la décision. Si le banc de charge actuel ne mesure que le coût CPU, compléter le banc temps réel avec le même peloton. Relever les verdicts de cadence et de FFB en plus du coût. Recette : vibreur, freinage braqué et couple au volant à Sebring ; arrêt/redémarrage en pente au lieu fixé par la décision. Obtenir la validation en jeu avant le déploiement. Sortie : manifeste qualifié et fiche A/B, ou motif de blocage chiffré.
