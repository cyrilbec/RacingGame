# Prompt 07 — Calibrer le sillage et la traînée du parc

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-sillage.md](contrat-sillage.md), [contrat-calibrage-aero.md](contrat-calibrage-aero.md).

- Objectif : appliquer les essais A1 à A5 aux quatre voitures livrées (`2024_porsche_992_gt3_r`, `mercedes_amg_gt3`, `porsche_992_gt3_cup`, `indycar_2026_road`), dans l’ordre du contrat, et régler `VirtualOriginFactor` et les `wakeSensitivity*`.
- Sources : celles du contrat par catégorie ; vérifier et citer les chiffres FIA de perte d’appui en suivant une voiture. Consigner valeur, source et incertitude dans chaque `SPECIFICATIONS.md` et dans `docs/aerodynamics.md`.
- Fichiers de départ : `content/vehicles/*/vehicle.json` (bloc `aerodynamics`), `src/RacingGame.Physics.Headless/Program.cs` (virages avec appui aéro ~729–737), scénarios du Prompt 01.
- Ne pas modifier les scénarios du Prompt 01 ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Recette en jeu : à Sebring, GT3 R derrière un adversaire, gain de vitesse en aspiration dans la ligne droite et sous-virage en virage rapide en air sale ; IndyCar à Road Atlanta en air sale. Obtenir la validation de l’utilisateur.
- Mode chantier : créer `src/RacingGame.Physics.Headless/fingerprints/chantier-calibrage.marker` s’il est absent. Mettre à jour `src/RacingGame.Physics.Headless/targets/<id>.json` de chaque voiture calibrée (le créer selon `targets.schema.json` s’il manque) avec les cibles sourcées, confiance `estimate` pour une estimation ; ne jamais aligner une cible sur la mesure courante. Donner une issue à chaque `ECART` de ces voitures (atteint, rattaché à une cible, réexprimé, supprimé) et la consigner dans la fiche de la voiture.
- Critère de sortie : valeurs réglées et sourcées, gains d’aspiration chiffrés, validation en jeu ou motif de blocage.
