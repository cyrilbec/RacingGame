# Prompt 07 — Migrer la Porsche Cup

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parc.md](contrat-parc.md), [C5](../../etudes/migration-physique/contrat-phenomenes.md), [C6](../../etudes/migration-physique/contrat-calibrage.md).

- Calibrer puis qualifier `content/vehicles/porsche_992_gt3_cup` selon le contrat et sa fiche SPECIFICATIONS. Couvrir ses montes, freinage, vibreurs et remise des gaz.
- Cibler Cup, transfert, roue en l’air et remise en contact. Garder intacts les seuils et scénarios du Prompt 01. Essai à Sebring et comparaison répétable à Daytona.
- Mode chantier : créer `src/RacingGame.Physics.Headless/fingerprints/chantier-calibrage.marker` s’il est absent. Mettre à jour `src/RacingGame.Physics.Headless/targets/<id>.json` de chaque voiture calibrée (le créer selon `targets.schema.json` s’il manque) avec les cibles sourcées, confiance `estimate` pour une estimation ; ne jamais aligner une cible sur la mesure courante. Donner une issue à chaque `ECART` de ces voitures (atteint, rattaché à une cible, réexprimé, supprimé) et la consigner dans la fiche de la voiture.
- Sortie : bascule autorisée par les preuves et validation en jeu, ou écart documenté.
