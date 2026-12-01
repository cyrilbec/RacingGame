# Contexte — modèle d'eau (plan 30)

## Problème

Le calage mouillé du plan 20 (`mesures-finales.md`) montre que W9 (ratio à 1 mm) et W10 (ratio à 2,5 mm) restent hors bande sur les trois voitures, et que la Cup n'a pas de valeur. Cause dans le code : `Aquaplaning.Lift` (`src/RacingGame.Physics/Simulation/Aquaplaning.cs`) utilise `FullLiftDepthMeters` = 0,3 mm : dès 0,3 mm d'épaisseur effective, λ atteint 1 à vitesse égale. Seul le seuil de vitesse dépend de l'épaisseur, au-delà de `ReferenceDepthMeters` (3 mm). Résultat : 0,5, 1 et 2,5 mm donnent le même grip à 80 km/h et à 220 km/h. Ce n'est pas un réglage : c'est la forme de la loi.

## Décision

Option retenue : une loi λ(h, v) graduée sur 0,1 à 2,5 mm, en gardant la structure Horne (vitesse d'envol proportionnelle à √p, modulée par l'épaisseur du film) et en remplaçant la saturation à 0,3 mm par une dépendance continue à l'épaisseur. Options écartées :
- Ne rien changer et déclarer W9/W10 informatives : le calage serait faux pour les pluies fortes, la décision de modèle reste ouverte.
- Régler `FullLiftDepthMeters` seul : ne sépare pas W8, W9 et W10 (mesuré au plan 20 : sans effet utile).

## Sources

- Horne, W. B. (1963), NASA TN D-1948 : vitesse d'envol (aquaplanage dynamique) ; base de `HorneCoefficient`.
- Gallaway et al. (1979) : dépendance à l'épaisseur du film.
- Mesures du plan 20 : `docs/plans/archives/20-calibrage-physique/mesures-finales.md` (après archivage).

## Risques

- Le recalage peut sortir les bandes sèches (sec inchangé au bit, mais la Cup mouillée peut bouger). Contrôle : toutes les bandes D et P restent dans leur plage.
- Essai en jeu impossible pour l'utilisateur : la validation reste headless, la sensation de glisse en pluie reste non vérifiée et doit être notée comme telle.

## Essai en jeu non vérifié

- Aucun essai en jeu, aucun test lancé (consigne de l'utilisateur : tests corrigés sur main à la fin). La sensation de glisse en pluie n'est pas vérifiée.
- Constante finale : `FullLiftDepthMeters` = 1,9 mm (valeur initiale du contrat : 1,0 mm), estimée à la main, sans mesure des bandes W8 à W10. Les prompts 02 et 03 n'ont pas été testés ; le scénario « aquaplanage gradué » n'a pas été relancé après l'ajustement.
- Estimation à la main (neuf, 200 kPa, 150 km/h, sculptures 0,4 mm) : λ(0,5 mm) 0 ; λ(1,0 mm) ≈ 0,25 ; λ(2,5 mm) ≈ 0,67. Écart ≥ 0,03, tous inférieurs à 1.
- Revue du diff : aucune erreur d'unité ni de signe dans `Aquaplaning.cs` ; documentation alignée sur 1,9 mm (`src/RacingGame.Physics/README.md`, `docs/tire-model.md`).

## Échecs préexistants connus (à corriger sur main)

- Calage (bandes W8 à W10 et autres bandes mouillées du plan 20, calage non validé).
- Audio FMOD et contrat audio (ressources LFS absentes).
- Empreintes (véhicules, surfaces, spéciales).
- LED Cup.
- Pneus pluie.
- Composé par essieu.
