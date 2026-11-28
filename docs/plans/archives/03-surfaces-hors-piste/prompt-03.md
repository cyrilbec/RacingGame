# Prompt 03 — Frottement par surface, facteur pneu, vibreurs, herbe mouillée, pneus sales

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-types.md](contrat-types.md), [contrat-catalogue.md](contrat-catalogue.md).

1. Courbes de frottement : le modèle à brosses lit les pics, la glisse et l'échelle de vitesse du catalogue. Sur sol meuble (gravier, sable), le pic doit être tardif et la chute faible, à la manière de Janosi-Hanamoto : vérifier que le modèle existant le permet, sinon ajouter une forme monotone dans `TireForceModel`. L'herbe chute fortement avec la vitesse de glissement.
2. **Facteur par pneu** : lire `physics.tires.frontModel/rearModel.offTrackGrip` (contrat `OffTrackGripFactors`, bornes 0,5 à 1,5, absent = 1) et multiplier le μ hors piste de chaque essieu par le facteur de la surface. Renseigner les valeurs de la Porsche, mettre à jour `vehicle.schema.json`, et documenter l'ajout pour la Mercedes à venir.
3. **Vibreurs** : profil `Curb` = profil `TarmacDry` × `DryGripFactor`, ou profil `TarmacWet` × `WetGripFactor` si l'échantillon est mouillé, avec la fraction de glisse du catalogue et le facteur pneu `Curb`. Pas d'enfoncement. La géométrie des vibreurs (`KerbScenarios`) n'est pas touchée.
4. **Humidité** : `WetFrictionFactor` s'applique proportionnellement à `WaterDepthMeters` de l'échantillon, ou à l'état de piste mouillée s'il existe. Avec `WetFrictionFactor` 0,55, la terre mouillée devient la boue.
5. **Pneus sales** (fichier `VehicleSimulator.TireContamination.cs`, contrat `TireContaminationSpec`) : chaque roue a une contamination de 0 à 1 qui croît avec la distance et l'énergie de glissement sur herbe, terre, sable ou gravier. Sur l'asphalte et les vibreurs, elle réduit μ de `MaxGripLoss` × contamination, puis décroît avec la distance (`CleanDistanceMeters`, plus vite en glisse). Mémoriser par roue la quantité perdue à chaque pas et la surface d'origine dominante. Exposer pour prompt 08 `internal float TakeShedContamination(int wheel, out SurfaceType origin)`, qui rend la quantité perdue depuis le dernier appel (0 à 1) puis la remet à zéro. Contamination publiée dans la télémétrie.
6. Scénarios `OffTrackGripScenarios.cs` :
   - Freinage de 100 à 0 km/h avec ABS : herbe sèche de 2,5 à 4,5 fois la distance sur l'asphalte ; herbe mouillée au moins 1,6 fois l'herbe sèche ; terre plus courte que l'herbe.
   - Rayon constant à 60 km/h : accélération latérale sur la terre entre 0,55 et 0,8 g.
   - Deux roues droites dans l'herbe, ligne droite et freinage : le lacet part vers l'herbe (signe vérifié).
   - Retour sur l'asphalte après 3 s de patinage dans l'herbe : grip réduit, puis revenu à plus de 95 % après 500 m.
   - Sans contact hors piste, contamination nulle et résultats sur l'asphalte inchangés.
   - Facteur pneu : herbe à 0,85 → distance de freinage sur l'herbe plus longue qu'avec un facteur 1 (rapport entre 1,1 et 1,25) ; sans bloc `offTrackGrip`, résultats identiques au facteur 1.
   - Vibreur : sur un rayon constant à cheval sur un vibreur plat, l'accélération latérale au sec vaut entre 88 % et 98 % de celle sur l'asphalte. Sous la pluie, l'écart entre vibreur et asphalte mouillé est plus grand qu'au sec.
   - `TakeShedContamination` : la somme des quantités rendues sur 500 m d'asphalte est égale, à 1 % près, à la baisse de contamination de la roue.
7. Doc : `docs/tire-model.md`, `docs/PHYSICS.md`, schéma et README de `surfaces.json`, `src/RacingGame.Client/vehicles/README.md` (`offTrackGrip`), `SPECIFICATIONS.md` de la Porsche.
