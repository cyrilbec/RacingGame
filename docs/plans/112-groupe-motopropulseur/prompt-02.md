# Prompt 02 — Sourcer les paramètres du parc

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-calibrage-gmp.md](contrat-calibrage-gmp.md).

- Objectif : remplir `docs/plans/etudes/groupe-motopropulseur/sources.md`, avec une ligne par paramètre de la table du contrat et par véhicule (`2024_porsche_992_gt3_r`, `mercedes_amg_gt3`, `porsche_992_gt3_cup`, `indycar_2026_road`). Chaque ligne donne la valeur, l’unité, la source (titre, éditeur, date, lien), l’incertitude et la mention « estimation » s’il y a lieu.
- Recherche web autorisée. Priorité : règlement IndyCar en vigueur (hybride : couple, puissance, énergie, rendements, récupération ; push-to-pass : hausse de pression, quota, durée, délai ; pression de suralimentation), BoP et fiches techniques des GT3 et de la Cup, catalogues d’étriers et de disques, littérature de friction et de thermique des freins (fonte et carbone-carbone), Heywood pour les frottements.
- Lire les valeurs actuelles dans `content/vehicles/<id>/vehicle.json` et `SPECIFICATIONS.md` ; signaler les écarts avec les sources.
- Aucun code ni manifeste modifié. Un paramètre sans source publique est marqué « estimation » avec sa plage et sa justification.
- Scénarios d’itération : aucun.
- Critère de sortie : table complète pour les quatre voitures, écarts signalés.
