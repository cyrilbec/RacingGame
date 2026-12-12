# Prompt 06 — Migrer l’AMG GT3

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parc.md](contrat-parc.md), [C4](../../etudes/migration-physique/contrat-tangent-ffb.md), [C5](../../etudes/migration-physique/contrat-phenomenes.md), [C6](../../etudes/migration-physique/contrat-calibrage.md).

- Calibrer puis qualifier `content/vehicles/mercedes_amg_gt3` selon le contrat et sa fiche SPECIFICATIONS. Couvrir ses montes, le freinage en appui et une transition sec/humide. Vérifier le couple de direction et le différentiel de comportement historique/nouveau mode sur les commandes enregistrées.
- Cibler AMG, pluie, charge, direction et freinage. Garder intacts les seuils et scénarios du Prompt 01. Essai à Sebring.
- Mode chantier : créer `src/RacingGame.Physics.Headless/fingerprints/chantier-calibrage.marker` s’il est absent. Mettre à jour `src/RacingGame.Physics.Headless/targets/<id>.json` de chaque voiture calibrée (le créer selon `targets.schema.json` s’il manque) avec les cibles sourcées, confiance `estimate` pour une estimation ; ne jamais aligner une cible sur la mesure courante. Donner une issue à chaque `ECART` de ces voitures (atteint, rattaché à une cible, réexprimé, supprimé) et la consigner dans la fiche de la voiture.
- Sortie : bascule autorisée par les preuves et validation en jeu, ou écart documenté.
