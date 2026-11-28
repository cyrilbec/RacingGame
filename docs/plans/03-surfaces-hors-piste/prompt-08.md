# Prompt 08 — Débris sur la piste : couche, dépôt, balayage, adhérence

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-types.md](contrat-types.md), [contrat-physique.md](../archives/02-gomme-piste/contrat-physique.md).

S'appuie sur les contrats du chantier gomme-piste (`RubberGrid`, `RubberSettings`, `TrackRubberState`, formule de `GripFactor`) et les **étend sans les renommer**.

1. **Couche `Debris`** dans `RubberGrid` : `Span<float> Debris`, valeurs de 0 à 1. `Sample` reçoit une surcharge avec `out float debris`. Le format `RRB1` passe en version 2 : la version 1 se lit toujours, avec `Debris = 0`. `ContentHash` inclut la couche.
2. **Dépôt** (dans le solveur, au même endroit que le dépôt de gomme) : à chaque pas, pour chaque roue en contact avec `Asphalt` ou `Curb`, `TakeShedContamination` donne la quantité perdue. Elle est multipliée par `RubberSettings.DebrisPerContamination`, puis déposée au point de contact avec `Splat` sur un rayon `DebrisSplatRadiusMeters` (0,3 m). Les roues qui patinent ou dérivent hors piste près du bord projettent aussi du gravier sur la piste, proportionnellement à la vitesse de glissement (`DebrisThrowPerJoule`, 0 par défaut si la calibration est incertaine).
3. **Balayage** : comme pour les billes, les débris sous une roue chargée diminuent de `DebrisSweepPerMeter` par mètre roulé (0,08 par défaut). Ils diminuent plus vite sous la pluie : la terre est lessivée.
4. **Adhérence** : la formule de gomme-piste reçoit un terme `− c.DebrisLoss · debris`, au sec comme sous la pluie, avec `DebrisLoss` dans `RubberSurfaceCoefficients` (0,40 sur l'asphalte et 0,45 sur les vibreurs, estimations). La borne de [0,5 ; 1,2] est conservée. Avec `Debris = 0` partout, le facteur est identique au bit près à celui de gomme-piste.
5. **Rejeu et session** : la couche fait partie de l'état sauvegardé, comme `Marbles`. L'état de piste « neuve » remet les débris à zéro.
6. Scénarios `TrackDebrisScenarios.cs` :
   - Sortie de 3 s dans l'herbe puis 300 m d'asphalte : des débris apparaissent le long de la trajectoire de sortie, avec un maximum près du point de retour, et leur somme est cohérente avec la contamination perdue.
   - Rayon constant sur des débris à 1 : accélération latérale réduite de 30 % à 45 %.
   - 20 passages sur la même ligne : les débris baissent d'au moins 80 %.
   - Lecture d'une carte `RRB1` version 1 : débris nuls.
   - Rejeu déterministe avec des débris.
7. Doc : `docs/replay.md`, section « Gomme sur la piste » du README physique (complétée par « Débris »), `docs/plans/gomme-piste.md` (note de renvoi vers ce chantier), `docs/PHYSICS.md`.
