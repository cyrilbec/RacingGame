# Mercedes-AMG GT3 Evo — Spécifications

> Squelette M0 : `physics` recalé par M3 (sauf blocs M6). Chaque lot remplit sa section.

## Références constructeur

Configuration de référence : Mercedes-AMG GT3 Evo (2020 et après), hors BoP, moteur M159 6,2 L à son niveau d'homologation « plein » (550 ch, 650 N·m).

| Donnée | Valeur | Statut |
|---|---|---|
| Moteur | V8 6,2 L atmosphérique M159, carter sec (cylindrée 6 208 cm³) | Constructeur ; la page Haupt Racing donne 6,3 L pour la GT3 d'origine |
| Puissance / couple | ≈ 550 ch (405 kW) à 7 300 tr/min ; ≈ 650 N·m à 4 800 tr/min, selon BoP | Constructeur (via Haupt Racing) |
| Régime maximal | 7 600 tr/min (coupure), ralenti 1 200 | Estimation |
| Masse | « moins de 1 285 kg » selon BoP : 1 205 kg à vide + pilote 80 kg = 1 285 kg | Constructeur ; répartition à vide estimée |
| Dimensions | 4 746 × 2 049 × 1 238 mm | Constructeur (via Haupt Racing) |
| Empattement | 2,63 m (base AMG GT ; l'Evo peut différer) | Estimation |
| Voies AV / AR | 1,665 / 1,625 m | Estimation |
| Réservoir | 120 L (≈ 88 kg à 0,735 kg/L), demi-plein par défaut (44 kg) | Constructeur |
| Boîte | séquentielle 6 rapports en transaxle (AMG) ; rapports 2,857 / 2,133 / 1,667 / 1,375 / 1,158 / 1,000, marche arrière 2,6, pont 3,4 (≈ 288 km/h au rupteur en 6e) | Type : constructeur ; rapports et pont : **estimations** |
| Pneus / jantes | 325/680-18 AV, 325/705-18 AR (rayon moyen retenu 0,346 m), jantes forgées 18" | Presse (carsales) |
| ABS / TC | ABS « multi-réglable » et antipatinage optimisé pour l'usure des pneus ; nombre de niveaux non publié | Constructeur ; 12 niveaux estimés |
| Freins | disques acier AV/AR, répartition ajustable ; couples 3 000 / 2 050 N·m par roue (59 % AV) | **Estimation** |
| Limiteur de stand | 60 km/h | Estimation (dépend du circuit) |

Sources : [Haupt Racing Team](https://hauptracingteam.de/en/mercedes-amg-gt3.html), [Mercedes-AMG Customer Racing](https://customerracing.mercedes-amg.com/en/vehicles/mercedes-amg-gt3.html) (page inaccessible en lecture automatique, consultée via les résultats de recherche), [carsales.com.au](https://www.carsales.com.au/editorial/details/mercedes-amg-gt3-racer-upgraded-119115), [lapmeta](https://www.lapmeta.com/pt/model/544) (≈ 1 300 kg, 2 050 mm, base communautaire). Rapports de boîte, voies, empattement et freins : aucune source trouvée, valeurs plausibles à confirmer par la fiche d'homologation SRO.

## Modèle GLB et nœuds

_À remplir (M1)._

## Modèle et réglages RacingGame

`physics` est entièrement recalé sur l'AMG GT3 Evo (la copie provisoire de la Porsche est remplacée), à l'exception de `aerodynamics`, `aerodynamicDragKgPerMeter`, `chassisGroundProbes` et `chassisCollisionSpheres`, repris de la Porsche jusqu'à M6.

- **Masse** : 1 329 kg (1 205 à vide + pilote 80 + 44 de carburant), 48 % sur l'essieu avant, centre de gravité à x = −0,053 m. Composants `chassis` 860 kg, `engine` 255 kg (x = +0,78, moteur avant central), `gearbox` 90 kg (x = −1,05, transaxle), `fuel`, `driver`. Positions et inerties : **estimations** (répartition 48/52 retenue pour une GT3 à moteur avant ; inerties propres approximatives).
- **Pilote** : position estimée (x −0,35 ; y +0,33, conduite à gauche ; z 0,45), à recaler sur `DriverEye` quand M1 l'aura posé.
- **Moteur** : courbe de 360 N·m à 1 200 tr/min à 650 N·m à 4 800 tr/min (pic), 405 kW à 6 800–7 300 tr/min, 490 N·m au rupteur. Inertie 0,24 kg·m². Limiteur : souple 7 450, coupure 7 600, reprise 7 350 tr/min. Frein moteur 28 N·m au ralenti, 140 N·m au rupteur. Courbe reconstruite à partir des deux points constructeur : estimation.
- **Boîte** : séquentielle à crabots, dynamique de passage et embrayage de la Porsche (capacité d'embrayage portée à 1 000 N·m). Rapports et pont : estimations (voir plus haut).
- **Différentiel** arrière autobloquant : précharge 80 N·m, verrouillage 40 % en accélération, 25 % en décélération (estimation).
- **Direction** : rapport 13, braquage maximal 0,46 rad, chasse 0,14 rad, inclinaison du pivot 0,12 rad, déport 10 mm, Ackermann 0,35 (estimations ; relief de retour de force `cues` repris de la Porsche, déjà réglé pour le Moza R12). Réglage fin à faire en jeu.
- **Suspension** : ressorts AV / AR 92 / 98 kN/m, barres anti-roulis 22 / 10 kN/m, débattement 95 mm (estimations, moteur avant donc ressort avant plus raide que la Porsche).
- **Aides** : ABS et TC repris de la Porsche (niveaux 12, défauts 8 et 6). `pitLimiter` 60 km/h, `fuel` 88 kg, consommation spécifique 285 g/kWh, `engineThermal` repris de la Porsche.
- **Surfaces** : profils de la Porsche (multiplicateurs de grip du composé). Les erreurs de schéma `surfaces/tarmac*` sont préexistantes (la Porsche les a aussi).

Contrôles : `--check-vehicle mercedes_amg_gt3` PASS. Aucun essai en roulage ni calage sur télémétrie : à faire (voir `docs/vehicle-calibration.md`).

## Aérodynamique

_À remplir (M6)._

## Écran du tableau de bord et réglages du cockpit

**Réglages du cockpit (M3)** : ABS 12 niveaux (défaut 8) et antipatinage 12 niveaux (défaut 6), échelles de glissement 1,8 à 0,6 et de vitesse 0,5 à 1,5, comme la Porsche (le nombre de niveaux de l'AMG n'est pas publié : estimation). Répartition de freinage −6 à +6 points par pas de 0,5. Cartographie de pédale : 10 niveaux, défaut 0. Cartographies moteur : `RACE` (neutre), `SAVE` (couple 0,90, débit 0,88, pédale adoucie 1,1), `WET` (couple 0,85, exposant 1,35, débit 0,90), toutes estimées. L'écran du tableau de bord est rempli par M5.

_Écran : à remplir (M5)._

## LED du tableau de bord

_À remplir (M5)._

## Masses non suspendues et pneus

Masse et répartition statique à l'avant : 1 329 kg / 48 % (1 205 kg à vide + pilote 80 kg + demi-plein 44 kg), estimée. Masse non suspendue par roue AV / AR : 38 / 41 kg (estimation, jantes forgées 18"). Raideur radiale par pneu AV / AR : 280 / 290 kN/m, amortissement radial 1 300 / 1 400 N·m·s⁻¹ (repris de la Porsche, à peine ajustés). Pneus 325/680-18 AV et 325/705-18 AR : rayon retenu 0,346 m pour les deux essieux (680 mm donne 0,340 m, 705 mm donne 0,3525 m), largeur 0,325 m, charge nominale 3 300 / 3 600 N, masse de pneu 13,5 / 14,5 kg. Composé, modèle thermique, usure et plats de pneu (4,5 mm/MJ, 3 mm) repris de la Porsche : **estimations**, sans donnée du manufacturier.

## Ralenti

`engine.idleCombustionFluctuation` : 4 événements par tour (V8 : quatre allumages par tour de vilebrequin), amplitude périodique 0,09, variabilité de cycle 0,03. Ralenti à 1 200 tr/min, calage à 600 tr/min. Estimations (V8 de 6,2 L à gros volant, moins lobulé que le flat-six de la Porsche), à affiner par télémétrie.

## Audio

_À remplir (M2). Banque `audio/rss_gtm_mercer_v8.bank` (170 Mo) versionnée via Git LFS (`.gitattributes`, décision D2)._

## Attribution du modèle

_À remplir (M1)._
