# Prompt 13 — Migrer la Porsche GT3 R

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parc.md](contrat-parc.md), [C5](../../etudes/migration-physique/contrat-phenomenes.md), [C6](../../etudes/migration-physique/contrat-calibrage.md).

- Calibrer puis qualifier `content/vehicles/2024_porsche_992_gt3_r` selon le contrat et sa fiche SPECIFICATIONS (la créer selon le modèle des autres voitures si elle manque). Couvrir ses montes, freinage, vibreurs et remise des gaz. Reprendre la conversion `kinematics` au levier² et la bascule `physicsModel` comme pour l'IndyCar (prompt 05) et l'AMG (prompt 06) ; le manifeste d'origine va dans `variants/<id>.historique.json`.
- Cibler GT3 R, transfert, roue en l’air et remise en contact. Garder intacts les seuils et scénarios du Prompt 01. Essai à Sebring et comparaison répétable à Daytona.
- Mode chantier : utiliser `src/RacingGame.Physics.Headless/fingerprints/chantier-calibrage.marker` (déjà posé par le prompt 05). Mettre à jour `src/RacingGame.Physics.Headless/targets/2024_porsche_992_gt3_r.json` (le créer selon `targets.schema.json` s’il manque) avec les cibles sourcées, confiance `estimate` pour une estimation ; ne jamais aligner une cible sur la mesure courante. Donner une issue à chaque `ECART` de cette voiture (atteint, rattaché à une cible, réexprimé, supprimé) et la consigner dans sa fiche.
- Sortie : bascule autorisée par les preuves et validation en jeu, ou écart documenté.
