# Modèle de pneus

Ce modèle est une approximation de simulation et ne prétend pas reproduire LMU ni les calibrations des constructeurs. Les mesures affichées sont des indicateurs, pas une télémétrie instrumentée.

## Dimensions et usage des montes

| Véhicule | Montage retenu | Type / usage | Statut et confiance |
|---|---|---|---|
| Porsche 911 GT3 R (992) 2024 | AV 300 mm, AR 310 mm, rayon 347,5 mm (valeurs du manifeste) | pneu slick de course GT3 | Dimensions du manifeste `vehicle.json`; ni marque ni composé fixés ici. Confiance moyenne pour la taille, faible pour le reste. |
| Mercedes-AMG GT3 | AV et AR 325 mm, rayon 346 mm (valeurs du manifeste) | pneu slick de course GT3 | Même statut. |
| Porsche 911 GT3 Cup (992) | AV 300 mm, AR 310 mm, rayon 355 mm (valeurs du manifeste) | pneu slick de course Cup | Même statut. |

Source : dimensions et masses des manifestes. Les valeurs chiffrées des sections suivantes sont celles de la Porsche 911 GT3 R, sauf mention contraire.

## Réglage de simulation

### Fiche de pneu

La fiche compacte `tools/content/tire_sheets/porsche_992_gt3r_dry.json` (la Cup a la sienne) décrit les paramètres du composé et leurs sources. Elle porte aussi, par essieu (`axles`), le rayon, la charge et la pression nominales, la raideur radiale et les paramètres de la brosse discrétisée (`physicsModel.<essieu>`). `python -I tools/content/tire_sheet.py <fiche.json>` produit le fragment de composé du manifeste, les courbes Fy/Mz de chaque essieu en CSV (`artifacts/tire-sheet/`) et leurs chiffres (Cα, chasse au petit glissement, pics, MzRatio), calculés par l'oracle `tools/pneu/brosse_discretisee.py` en balayage stationnaire, roue seule à la pression nominale ; `--check <vehicle.json>` compare la fiche au manifeste (`--axle`, `--compound`). Une fiche peut porter `axles.<essieu>.lateralGripScale` (1 par défaut) : facteur du grip latéral de cet essieu (la Cup : 1,05 à l'arrière).

Pour la fiche Porsche (charge nominale avant, 3 100 N), à charge relative 1 puis 2, l’outil donnait respectivement une raideur Cα de 2 540,9 et 3 707,4 N/°, un pic de Fy à 8,0° et 9,8°, un pic de Mz à 3,3° et 4,0°. Ces chiffres datent d’avant le retrait de la clé `peakSlipAngleLoadExponent` (plan 123, voir « Angle de saturation et couple de direction ») et n’ont pas été relancés : relancer l’outil pour les confirmer.

### Paramètres du manifeste

Les réglages thermiques et d’adhérence sont des valeurs de calibration du jeu, pas des données constructeur ; leur confiance est faible. Les champs de `tires` et de `suspension` qui les portent :

- `inertiaKgM2` de `frontModel` et `rearModel` (estimée) : rotation de chaque roue et thermique des freins.
- `tires.wheelInertiaKgM2` (1,35 kg·m² par défaut, strictement positive) : limite de transfert des différentiels, inertie ramenée à l’arbre de boîte, régularisation du glissement à basse vitesse, résolution implicite de l’adhérence statique.
- `tires.staticStiffness` (95), `tires.staticVelocityDamping` (0,85) et `tires.longitudinalSlipStiffness` (5,2, raideur longitudinale par défaut des profils de surface) : voir [PHYSICS.md](PHYSICS.md#constantes-de-pneu-du-manifeste).
- `massKg` : estimation. La dynamique verticale utilise la masse totale non suspendue et ne lui ajoute pas une seconde masse.
- `carcassStiffnessNPerM` : règle l’apport de flexion à l’échauffement. La raideur radiale verticale reste le champ `unsprungWheel.tireRateNPerMeter` du manifeste.
- `heatCapacityJPerC`, `carcassTimeSeconds` (constante de transfert), `nominalPressureBar`, `optimalMinC` / `optimalMaxC` (fenêtre) et `wearRate` : pilotent le modèle spatial.
- `coldGripFloor` (0,5 à 1 admis ; 0,90 à l'avant et 0,92 à l'arrière sur les trois GT3 : estimations ; 0,95 sur l'IndyCar) et `coldGripCurveExponent` (0 = montée linéaire, 1 à 4 = courbe lisse ; 1,5 sur les trois GT3 : voir « Adhérence à froid ») ; l'effet de la pression passe par les clés `pressure*` de `physicsModel`.

| Véhicule | Masse / inertie pneu | Carcasse et refroidissement | Pression / fenêtre | Usure |
|---|---|---|---|---|
| Porsche 911 GT3 R | AV 300 mm, 13 kg / 1.55; AR 310 mm, 14 kg / 1.75 kg·m² | AV 250 kN/m, 13.3 kJ/°C, 18 s; AR 265 kN/m, 14.4 kJ/°C, 20 s | 1.95 bar; 65–100 °C; froid .83 (AV) / .85 (AR) | taux .002; perte max 30% |

### Résolution thermique et coût

La résolution de calcul est de 3 bandes (intérieur/centre/extérieur) × 8 secteurs circonférentiels = 24 cellules par roue (96 au total), plus une température de carcasse par roue. Les huit secteurs donnent un compromis entre irrégularités localisées et coût sur un solveur à 400–1000 Hz ; ce n’est pas une mesure de résolution physique réelle. Le modèle utilise une température ambiante fixe de 20 °C ; ses coefficients de refroidissement selon la vitesse et l’eau restent estimatifs. L’état est préalloué.

Le scénario dédié mesure les allocations et le coût : 0,0069 ms par pas pour quatre pneus (96 cellules), 0 octet alloué sur 4 000 pas dans cet essai. Le résultat varie selon le processeur. L’écart mesuré à 400/800 Hz sur cinq secondes est de 0,061 °C et 4,47e-5 d’usure. Un instantané de valeur transporte température/usure des 96 cellules sans allocation dans le pas physique.

### HUD des pneus

- Le HUD place quatre pneus en bas à droite, dans l’ordre avant gauche, avant droite, arrière gauche, arrière droite. Les cellules sont projetées sur un U ouvert vers le haut : les 8 secteurs suivent le contour et les 3 bandes occupent son épaisseur.
- Pour éviter que la zone de contact tournante ne fasse clignoter le dessin, chaque bande reprend la température maximale de ses 8 secteurs : la couleur reste stable sur le contour tout en montrant la bande la plus chaude de chaque zone latérale.
- Le bleu → vert → rouge indique froid → fenêtre optimale → chaud, selon la fenêtre configurée de l’essieu.
- Le U est la vue de côté du pneu (arc de ±80° autour du contact, à l’échelle de la géométrie mesurée sur le maillage) et une petite coupe arrière à sa droite montre la bande, les flancs et la ligne de sol.
- Ces contours viennent de la forme réellement dessinée sur le pneu 3D (`TireShapeParameters`, issue de `TireDeformationVisualizer` avec ses gains, bornes et lissage) à travers `TireHudProfile` (`RacingGame.Physics/Presentation`), qui passe chaque point par `Displace`, le jumeau CPU du shader : écrasement radial, décalage longitudinal (vue de côté), décalage latéral, inclinaison du sol et gonflement du flanc (coupe) sont donc ceux de la voiture.
- Une déformation réelle de quelques millimètres tient dans moins d’un pixel : le HUD multiplie tous les canaux par le même facteur `TireHudProfile.Magnification` (×6, affichage seulement), borné à 60 % de la hauteur du flanc et ±0,35 rad pour l’inclinaison.
- Si le pneu 3D n’est pas déformé (option désactivée, maillage absent), le HUD dessine le pneu au repos avec une géométrie générique (R 0,35 m, Rb 0,23 m, demi-largeur 0,15 m).
- À côté figurent la température moyenne et l’usure globale, définie comme la moyenne des 24 cellules en pourcentage.
- Les températures ou fenêtres indisponibles donnent des couleurs neutres plutôt que des seuils supposés. Le HUD n’affiche pas la pression. Les plages affichées restent provisoires.

## Modèle d’efforts à brosses

Le solveur calcule les efforts de glissement avec un modèle à brosses à glissement combiné : la bande adhère au sol à l’avant de l’empreinte, puis glisse à l’arrière quand la contrainte dépasse le frottement local. L’effort latéral et le couple d’auto-alignement viennent de la même empreinte. Quand la zone de glissement grandit, la chasse pneumatique diminue avant que l’effort latéral atteigne son maximum. Le couple au volant monte donc, culmine, puis s’allège avant la limite ; ce signal est celui que l’on recherche dans un simulateur à modèle physique comme rFactor 2. Les équations et les paramètres sont décrits dans [Forces des pneus](../src/RacingGame.Physics/README.md#forces-des-pneus). Le modèle n’utilise ni données ni fichiers de pneus de rFactor 2.

### Hors piste et contamination

Hors piste, les coefficients de pic et de glisse proviennent du catalogue global [surfaces.json](../content/surfaces/surfaces.json) (voir [PHYSICS.md](PHYSICS.md#surfaces-hors-piste)), et non du manifeste du véhicule. Le gravier et le sable ont un pic plus tardif et une faible chute ; l'herbe perd davantage d'adhérence en glisse. Chaque essieu peut multiplier le coefficient par `offTrackGrip` (défaut 1, de 0,5 à 1,5 par surface). Les vibreurs utilisent le profil d'asphalte sec ou mouillé multiplié par les facteurs du catalogue. Un sol hors piste mouillé applique son facteur humide dès qu'une profondeur d'eau est présente (sans état d'eau ; avec lui, voir « Humidité continue et aquaplanage »).

La contamination est suivie par roue et surface d'origine. Elle augmente avec la distance et l'énergie de glissement sur les sols meubles ; sur asphalte et vibreur, elle réduit l'adhérence puis décroît exponentiellement avec la distance, plus vite en glisse. Les quantités perdues sont conservées jusqu'à leur consommation par le modèle de dépôt.

### Angle de saturation et couple de direction

L'angle de saturation n'a plus de réglage : la clé `peakSlipAngleLoadExponent` est retirée (plan 123). Le chargeur la refuse dans un composé (clé morte) comme dans `physicsModel` (paramètre dérivé, jamais saisi) ; aucun manifeste ne la porte, et le champ `PeakSlipAngleLoadExponent` du profil de surface, que `TireLoadScaling` lit encore (formule : [Forces des pneus](../src/RacingGame.Physics/README.md#forces-des-pneus)), reste à 0 sur les quatre voitures livrées : l'échelle de charge est sans effet. L'angle des pics de Fy et de Mz émerge de la brosse discrétisée, qui les fait dépendre de la charge (commentaires de `AlignmentTorqueAB` et de `RampToLimit`).

Le couple de direction qui en découle est un **couple d’alignement pur** (38 N·m en virage rapide pour la Porsche). L’allègement à la limite et le rappel au décrochage viennent du seul effondrement de la chasse pneumatique (plus aucune composante synthétique : `GripUtilization` reste de la télémétrie). Voir le [guide du retour de force](force-feedback.md#composantes-physiques).

### Calibration sur sec de la Porsche 911 GT3 R

Valeurs du slick du manifeste sur asphalte sec, estimées et non mesurées :

| Paramètre | Valeur | Effet |
|---|---|---|
| `lateralGrip` / `longitudinalGrip` | 1,92 avant et 2,02 arrière / 1,85 (Porsche 992) | Frottement de pic à charge nominale, `loadSensitivity` 0,15 |
| `peakSlipAngleDegrees` | 6,5° (estimation) | Valeur déclarée seulement : la brosse discrétisée ne la lit pas, l'angle de pic de `Fy` vient de ses raideurs (mesuré à la charge nominale : 6,4° avant et arrière de la GT3 R, de l'AMG et de la Cup avant ; 6,8° à l'arrière de la Cup ; `tools/content/tire_sheet.py`, calcul hors jeu à 17 m/s). La valeur déclarée sert encore à la pente de la brosse analytique et au pilote du banc de tour (limite de dérive avant `α* + 0,5°`). Cα et MzRatio inchangés (GT3 R avant 2 368 N/° et 0,377, arrière 2 921 N/° et 0,378 ; AMG avant 2 288 et 0,378, arrière 2 803 et 0,377 ; Cup avant 1 832 et 0,379, arrière 2 236 et 0,384) |
| `brakeSlip` / `tractionSlip` | κ* 0,16 / 0,13 (traction) ; bloqué 0,73, patinage 0,80 | L’ABS (0,12) et l’antipatinage (0,11) agissent à environ 98 % de l’effort maximal |
| `lateralSlidingGripFraction` / `slidingVelocityScaleMps` | 0,80 / 5 m/s | Un slick garde 85 à 95 % de son effort latéral à 2·α_pic ; valeur de l'effet à 15° et 30 m/s : à confirmer |
| `lateralRelaxationLengthMeters` | 0,27 m (sec et mouillé) | Retard de carcasse, même carcasse sur les deux surfaces |

L'AMG et la Cup ont le même `lateralSlidingGripFraction` (0,80) et le même `tractionSlip.peakSlipRatio` (0,13) sur sec . Les effets chiffrés de la dernière colonne n'ont pas été remesurés depuis le dernier recalage du slick sec : à confirmer au banc `--limit`, qui mesure la forme de ce modèle (cibles : `targets/*.json`, [calibration-references.md](calibration-references.md)).

Sur mouillé, la Porsche garde la même carcasse et donc une raideur de dérive proche du sec, avec un frottement plus faible, et une sensibilité à la charge de 0,12 sur les deux composés (estimation, proche des 0,15 du sec ; elle valait 0) : à la charge nominale l'adhérence ne bouge pas, elle baisse de 5 % à 1,5 fois la charge et monte de 9 % à 0,5 fois. L’empreinte sature ainsi plus tôt (`peakSlipAngleDegrees` 6°), conserve 0,82 du pic en glisse et perd son adhérence sur 4 m/s de glissement excédentaire. Les sols meubles et la bordure ont leurs fractions de glisse dans le catalogue [surfaces.json](../content/surfaces/surfaces.json).

### Humidité continue et aquaplanage

Avec un `TrackWaterState` (météo non sèche), la hauteur d'eau `h` sous l'empreinte vient de la grille d'eau, une projection par roue et par pas, et l'humidité `w = 1 − exp(−h / H0)` (H0 = 0,28 mm, voir [calibration-references.md](calibration-references.md#constante-deau-wetnessreferencemeters-h0)) remplace l'indicateur sec/mouillé. L'asphalte répartit son poids entre le profil sec (1 − w) et le profil mouillé (w) ; la gomme déposée sur la piste reçoit le même `w` ; le vibreur et le sol hors piste interpolent leurs facteurs de catalogue avec `w`. Sans état d'eau, la règle binaire sec/mouillé reste en vigueur, au bit près. Détail : [Adhérence mouillée et aquaplanage](../src/RacingGame.Physics/README.md#adhérence-mouillée-et-aquaplanage).

L'aquaplanage par roue remplace la formule linéaire du profil mouillé. La formule de Horne `v_H = 1,76 √p` (p en kPa, pression instantanée) et la portance `λ` sont décrites dans le README du moteur physique ; la hauteur d'eau effective est `h_eff = max(0, h − evacuationMm · bande restante)` (0 pour un slick). Effets : adhérence × `(1 − 0,85 λ)` et empreinte de la brosse discrétisée tronquée à `ξ_W = 1 − 2λ` (étape « Charge ») ; le couple d'auto-alignement en découle sans facteur sur la chasse.

Mesures (valeurs initiales à calibrer) :

- Un slick à 1,95 bar décolle à 66 km/h sous 3 mm (λ 0,98 à 95 km/h) et à 114 km/h sous 0,5 mm.
- Sur la Porsche, `λ` publié par roue (`AquaplaningLift01`) à 82 km/h sous 3 mm : 0,66.
- Le couple d'auto-alignement avant tombe alors de 91 % et la chasse de 80 % par rapport à un film de 0,05 mm à la même vitesse.

### Lever de pied en virage

Le test `lever de pied : virage stabilisé` (`tests/RacingGame.Physics.Tests/Pneus/LiftOffTests.cs`) tient un cercle de 90 m à 80, 90, 93 et 95 % de la vitesse limite, coupe les gaz en gardant le volant et mesure le dérapage de la caisse ; il tourne aussi avec l'arrière à 100 °C et l'avant à 70 °C, état atteint après quelques tours. Il exige moins de 8° de dérapage à 90 et 93 % sur les quatre voitures, arrière à 100 °C (à 95 % avec un arrière chaud, le cercle lui-même dépasse la limite du pneu). Réglages qui le tiennent : `hotGripLoss` 0,12 (perte à chaud douce, sinon l'arrière chaud perd son adhérence, glisse, chauffe davantage et part), capacité thermique ×1,4, grip latéral arrière +5 % sur la Cup (1,97) et +2 % sur l'IndyCar (1,62). Le train avant limite toujours en régime établi : la limite de virage ne change pas.

### Écart de température avant/arrière

L'arrière, chauffé par la traction (glissement longitudinal 3,6 MJ contre 1,5 à 1,9 MJ en latéral sur un essai de Sebring), finissait 40 °C au-dessus de l'avant, qui restait sous sa fenêtre (tour 5 : avant 59/55 °C, arrière 98/96 °C). Réglage par essieu des trois GT : `hysteresisLossFraction` avant à 0,6 (maximum admis), arrière à 0,33. Commun aux quatre voitures : refroidissement de la surface et de la masse arrière ×1,2 (`surfaceAirWPerC` 10,56, `bulkAirWPerC` 3,3, `roadWPerC` 39,6 sur la Porsche). Même essai : avant 78/68 °C, arrière 89/83 °C au tour 5, pression 2,0 bar, fenêtre atteinte en trois tours. Le contrôle `thermique pneu : chauffe sur Sebring` exige un écart moyen de 25 °C au plus au tour 4.

L'IndyCar a ses propres valeurs : 0,18 à l'avant et 0,12 à l'arrière sur le sec, 0,30 et 0,20 en pluie (`frontModelOverrides` et `rearModelOverrides` du composé). Son empreinte est deux fois plus courte que celle des GT, et la puissance varie en 1/L. Avec 0,6 et 0,4, elle recevait quatre fois l'énergie de la résistance au roulement.

Bilan qui fixe ces valeurs :

- L'hystérésis et la résistance au roulement sont la même perte. Le solveur retire `Crr · Fz · r · ω` à la roue ; la carcasse ne peut pas recevoir plus.
- Les termes Fx² et Fy² comptent dans ce total. Leur énergie vient du travail de glissement `F · v`, déjà donné à 85 % à la bande : les ajouter en plus crée de la chaleur.
- Bas de la fourchette : hystérésis totale égale au roulement, soit 0,145 et 0,10. Haut : roulement plus les 15 % du glissement que le pneu ne reçoit pas, soit 0,18 et 0,12.
- Le haut est retenu, par les températures : c'est lui qui suit le journal rFactor 2 ; le bas laisse l'avant trop froid. La position dans la fourchette est donc un ajustement.

Limite du modèle : l'hystérésis croît en Fz², le roulement en Fz. Une fraction calée au rythme de course chauffe trop peu à faible charge, d'où la valeur propre au pneu pluie. Contrôle : `thermique pneu : l'hystérésis de l'IndyCar ne dépasse pas la résistance au roulement`.

### Adhérence à froid

La loi thermique multiplie μ par `g(T)` sur la température moyenne de la roue : entre l'ambiante (20 °C) et `optimalMinC`, `g` monte de `coldGripFloor` à 1 ; dans la fenêtre `g = 1` ; au-delà de `optimalMaxC`, `g` descend de `hotGripLoss` sur 55 °C. Avec `coldGripFloor` à 0,95, le pneu froid ne se distinguait presque pas du pneu chaud. Sur les trois GT3, `coldGripFloor` vaut 0,90 à l'avant et 0,92 à l'arrière (estimations ; avec la pression à froid, l'adhérence de départ vise 0,82 à 0,85 de l'adhérence chaude, à confirmer en jeu) et `coldGripCurveExponent` 1,5. La montée linéaire avait une pente brusque à l'entrée de la fenêtre (une cassure à 65 °C) ; avec l'exposant `n > 1`, `g = 1 − (1 − plancher)(1 − u)^n`, `u` valant 0 à 20 °C et 1 à `optimalMinC` : la pente s'annule à l'entrée de la fenêtre, et pour un plancher de 0,90, `g` vaut 0,965 à 42,5 °C au lieu de 0,95. Sans exposant (0, défaut), le calcul est inchangé au bit près ; la perte à chaud (`hotGripLoss` 0,12) n'est pas touchée.

Équilibre à froid : les deux essieux suivent la même loi, mais l'arrière chauffe plus vite (glissement longitudinal de la traction : 3,6 MJ contre 1,5 à 1,9 MJ en latéral, voir ci-dessus) et son plancher est de 0,02 plus haut. Une voiture froide a donc, au pire, un arrière aussi adhérent que l'avant et plus souvent plus : sous-virage, stable. Le cas dangereux serait un avant plus chaud que l'arrière (arrière plus froid, donc moins adhérent, surtout sous les gaz) : le réglage thermique par essieu (`hysteresisLossFraction` avant 0,6, arrière 0,33 ; refroidissement arrière ×1,2) l'évite sur un tour lancé, mais un départ d'arrêt au stand avec des pneus froids, ou un long freinage avant, peut le provoquer brièvement : à contrôler en jeu. À cela s'ajoute la pression à froid (1,45 bar à 20 °C, `thermal.coldPressureBar`) : avec les termes de μ de la pression, le pneu froid de départ vaut environ 0,83 (avant) à 0,85 (arrière) de l'adhérence latérale chaude (0,90 et 0,92 × 0,92, calcul), remontée en quelques tours.

### Composés : slick et pneu pluie

`physics.tires.compounds` déclare plusieurs composés par voiture (`default`, `list`) ; le composé est choisi à la création de la simulation (`ToVehicleSpecs(tireCompound:)`, `StageSetup.TireCompound`) et ne change pas en cours de session. Chaque entrée porte son `compound` (caoutchouc par essieu), ses `surfaces` (`tarmacDry`, `tarmacWet`), `treadDepthMm`, `evacuationMm` (hauteur d'eau évacuée par les sculptures à bande pleine, au plus `treadDepthMm`) et `modelOverrides` : seuls les champs cités remplacent ceux de `frontModel` et `rearModel` (les deux essieux) ; `frontModelOverrides` et `rearModelOverrides` font de même pour un seul. Sans bloc `compounds`, `compound` et `surfaces` forment un composé unique `slick`, identique au bit près ; avec le bloc, ces deux clés de premier niveau sont refusées, comme un nom de composé inconnu. Les specs portent `TireCompoundName`, `EvacuationMeters` et `TreadDepthMeters` ; l'aquaplanage par roue lit `EvacuationMeters`. Le bloc `squeal` d'une entrée est encore accepté, mais n'a plus d'effet : le crissement est [calculé depuis les efforts](../src/RacingGame.Audio/README.md#contacts-calculés).

| Composé | Sec (× slick) | Mouillé (μ latéral) | Fenêtre | Surchauffe, usure | Sculptures |
|---|---|---|---|---|---|
| `slick` | 1 | 0,68 | 65–100 °C | `hotGripLoss` 0,12, `wearRate` 0,002 | 0 / 0 mm |
| `wet` (pneu pluie) | 0,80 | 0,99 (× 1,45) | 40–75 °C | `hotGripLoss` 0,45, `wearRate` 0,006, `heatCapacityJPerC` 6 500 | 3 mm, évacue 0,4 mm |

Les valeurs du pneu pluie sont des estimations de simulation (pas de donnée du manufacturier) ; l'AMG et la Cup ont les mêmes sculptures, fenêtre, surchauffe, usure et capacité thermique, avec leurs propres coefficients de grip. Le scénario exige que le pneu pluie neuf ait un λ inférieur à 0,5 à 200 km/h sous 1,5 mm d'eau (le slick au moins 0,5) et qu'usé à 70 % son aquaplanage commence au moins 5 % plus bas. La capacité thermique réduite (6 500 J/°C contre 13 300 à 14 400) fait dépasser 75 °C à la bande du pneu pluie après 120 s d'appui sur le sec, le slick restant dans sa fenêtre. Scénario : `pneus pluie` ([`WetTireScenarios`](../src/RacingGame.Harness/WetTireScenarios.cs)).

### Patch de pneu sur un dévers

Par défaut, le patch échantillonne cinq points à hauteur de sol : sur un dévers fort, la bande la plus haute du côté amont domine la hauteur et la normale.
Avec la clé de spéciale `tirePatchFollowsSlope` (`StagePackage`, `ITireContactPolicy`), les hauteurs des quatre points périphériques sont ramenées au plan tangent du point central (normale `n.Z > 0,5`), le patch suit donc la pente.
Sans la clé, ou sans plan tangent, le calcul reste inchangé au bit.

## Carrossage

Le carrossage `γ` est l’inclinaison du pneu vers l’intérieur (rad, positive = haut vers l’axe de la voiture) **par rapport au sol** : `γ = asin(côté · axe_roue · normale_sol)` (côté +1 à gauche, −1 à droite). Il réunit donc la géométrie de suspension (`steering.front.camberRadians` et son gain), le roulis de caisse et le dévers de la piste. Une roue sans carrossage de direction (arrière, ou avant sans bloc `steering`) y ajoute `staticCamberRadians` (positif = haut vers l’extérieur, comme `steering.camberRadians`). Les quatre paramètres suivants sont par essieu (`tires.frontModel`, `tires.rearModel`) ; **à 0 (défaut), le solveur est inchangé au bit près**. La Porsche 992 GT3 R et la Cup portent sur les deux essieux `camberThrustPerRad` 0,3, `camberGripOptimumRadians` 0,05 rad, `camberGripLossPerRad2` 5 et `camberLoadShiftPerRad` 4 (valeurs estimées), avec `staticCamberRadians` −0,035 rad à l’arrière de la R (−0,0648 sur la Cup) ; la Mercedes-AMG GT3 porte `camberLoadShiftPerRad` 4 (estimation, sans carrossage statique propre à l'arrière).

| Paramètre | Rôle | Formule |
|---|---|---|
| `physicsModel.front` ou `.rear` : `camberThrustPerRad` (rad⁻¹, 0 à 20, défaut : absent) | poussée de carrossage | `F = ∓ C_γ · γ · Fz · μ̄` (−  roue gauche, + roue droite), vers le côté où le pneu penche, ajoutée à la force latérale avant l’ellipse d’adhérence ; saisie dans `physicsModel`, plus dans `tires.*Model` (plan 120) |
| `camberOptimumRad` (rad, 0 à 0,2) et `camberCurvaturePerRad2` (rad⁻², 0 à 100 000), mêmes blocs | μ(γ) avec un optimum | `μ_y × max(0 ; 1 − k·(γ − γo)²)` : maximum 1 en γ = γo, symétrique autour de γo ; le grip longitudinal ne change pas |
| `camberLoadShiftPerRad` (rad⁻¹, 0 à 15, défaut 0) | charge sur les 3 bandes | `x = clamp(shift·γ, ±0,9)` : la bande intérieure reçoit ×(1+x) de l’échauffement et de l’usure, l’extérieure ×(1−x), le centre est inchangé (énergie conservée). Bande 0 = gauche du véhicule, 2 = droite ; l’intérieure d’une roue gauche est la bande 2 |

## Carcasse

La carcasse règle la **réponse transitoire** du pneu, sans changer son régime établi. Deux paramètres par essieu (`tires.frontModel`, `tires.rearModel`), tous deux à 0 par défaut (solveur inchangé au bit près). La Porsche 992 GT3 R, l'AMG et la Cup règlent `longitudinalRelaxationLengthMeters` à 0,05 m sur les deux essieux (estimation, reprise de la GT3 R pour l'AMG) ; aucun véhicule ne règle `carcassLateralDampingRatio`.

| Paramètre | Rôle | Formule |
|---|---|---|
| `longitudinalRelaxationLengthMeters` (m, 0 à 1, défaut 0 ; réel 0,05 à 0,3) | relaxation longitudinale | `κ_eff` suit le glissement `κ` par un filtre du 1er ordre en distance : pas `1 − e^(−V·dt/σx)`, `V = max(0,5 ; vitesse)`. Seule la force des brosses lit `κ_eff` ; le glissement publié et l’échauffement restent bruts. |
| `carcassLateralDampingRatio` (ζ, 0 ou 0,2 à 3, défaut 0) | carcasse latérale en ressort-amortisseur | remplace le filtre du 1er ordre : `e'' + 2ζω e' + ω²(e − α) = 0`, `ω = V/σy`, `σy` = longueur de relaxation latérale du profil de surface (charge, saturation inchangées). Intégration exacte sur le pas. Dépassement `exp(−πζ/√(1−ζ²))` sous ζ = 1, aucun écart statique. |

À l’arrêt, la carcasse n’écrit pas la déflexion statique : le mélange `staticBlend` reste seul maître de la force.

Couple de carrossage (facultatif, `physicsModel.<essieu>.camberAligningMomentArmMeters`, m, 0 à 0,1) : `Mz = ∓ k_γ · γ · Fz · (1 − saturation) · μ̄`, `saturation` la part de charge de l'empreinte qui glisse (forme MF : le terme s'efface quand le pneu sature). La poussée de carrossage s'applique derrière le centre de l'empreinte comme l'effort latéral, donc le couple est positif sur la roue gauche et négatif sur la roue droite pour un carrossage rentrant (symétrique entre les deux côtés, contrôlé par `RessentiPneuTests`) ; `k_γ` vaut 0,015 m (estimation prudente : 2,3 N·m à γ = 0,05 rad et 3,1 kN, soit 4 % du pic de `Mz` à la charge nominale). Absent, le couple est inchangé au bit près. Non modélisés : effet du carrossage sur l’angle de glisse de crête, carrossage dynamique arrière (gain à la course). Scénario : course `a-cercle-35m-gt3r` (plan 127).

## Brosse discrétisée

Voie unique du pneu (plan 123 : l'ancienne voie et la forme de chasse calée sont retirées et refusées par le chargeur), implémentée par `DiscreteBrushModel` ; le contrat pas à pas est `docs/plans/archives/123-mz-brosse-pression-pneu/contrat-brosse.md`, le prototype hors jeu `tools/pneu/brosse_discretisee.py`. Sources : Pacejka, *Tire and Vehicle Dynamics* (2012), chap. 3 (brosse, carcasse, chasse pneumatique) ; modèle TreadSim (empreinte discrétisée, advection).

- Empreinte : `ρ = min(F_z / k_z, 0,5 r)`, `a = √(2 r ρ)`, `N` éléments de centres `ξ_i = −1 + (2i+1)/N`, raideurs `k_x = c_px Δx`, `k_y = c_py Δx`, `Δx = 2a/N`.
- Charge parabolique `q_i = F_z w_i / W`, `w_i = (1 − ξ_i²) h_i` ; `h_i` coupe le côté de sortie quand l'eau soulève l'empreinte (`ξ_W = 1 − 2L`).
- Advection semi-lagrangienne à la vitesse `s = u_r + σ v_n` : le champ de déflexion `δ` est interpolé au pied de la caractéristique, l'élément entrant repart de 0 et accumule `v_s τ`.
- Couplage carcasse : classe glissant/adhérent fixée une fois par pas à `|v_s|`, puis dix itérations de point fixe sur le glissement de la base `v_sb = v_s − (e* − e)/dt` avec `e* = (A + S + B (v_s + e/dt)) / (c + B/dt)`.
- Frottement par élément : `δ_i = δᵗ_i min(1, g/u_i)` (glissant) ou `min(1, 1/u_i)` (adhérent), `g = κ + (1 − κ) exp(−|v_s|/v_ref)`.
- Sorties : `F = Σ f_i`, `M_b = Σ (x_i f_iy − y_i f_ix)`, `y_i = e*_y + δ_iy`, chasse `−M_b/F_y` ; poussée de carrossage, roulement, borne d'adhérence puis torsion à l'arrêt comme le modèle à brosses. Stationnaire en adhérence : `F_j = 2 c_pj a² v_sj / s` et chasse `(a/3)(1 − 1/N²)`.
- Pression : `GripFactor` multiplie `μ_x`, `μ_y` et `CarcassStiffness` les raideurs de carcasse (`TirePressureLaw`).
- Pression MF-Tyre 6.1 (Besselink et al. 2010), toutes les voitures, `dp = (p − p0)/p0` avec `p` la pression instantanée de la roue : `RadialStiffness = k_z (1 + p_fz1 dp)` (empreinte, dynamique verticale, tangente de suspension ; `_radialRate`), `CarcassStiffness = c (1 + p_cf3 dp)`, `GripFactor = max(FlatGripFloor = 0,15 ; 1 + p_p3 dp + p_p4 dp²)` (plancher d'estimation, voir ci-dessous). Clés d'essieu facultatives de `physicsModel` (0 si absentes) : `pressureRadialStiffnessFactor` [0, 1], `pressureCarcassLongitudinalFactor` et `pressureCarcassLateralFactor` [−1, 2], `pressureGripLongitudinalLinear|Quadratic` et `pressureGripLateralLinear|Quadratic` [−1, 1]. Valeurs des voitures basculées, toutes des estimations : `p_fz1 = 0,7` (exemple MF 6.1 : 0,7098), `p_cfx3 = p_cfy3 = 0,5`. Termes de μ des trois GT3 (estimations douces, les deux essieux) : latéral `p_py3` 0,06 et `p_py4` −1,0, longitudinal `p_px3` 0,05 et `p_px4` −0,8. `p0` est la `nominalPressureBar` de l'essieu (1,95 bar) ; l'optimum `dp* = −p3/(2 p4)` tombe à 0,03, soit 2,0 bar, la pression chaude établie, où le facteur vaut 1,001 (pas de pénalité) ; à ±0,3 bar de 2,0 bar il vaut 0,978 et 0,976 en latéral (−2,2 et −2,4 %), 0,983 et 0,980 en longitudinal ; à froid (1,45 bar) 0,92 en latéral. L'IndyCar garde ses termes à 0. Effet mesuré sur la 992 GT3 R (cercle de 24 m à 15 m/s) : couple de colonne −2,4 % de 1,45 à 1,95 bar.
- État : `PhysicsModelState.BrushDeflectionMeters` (`float[4·32·2·bandes]`, la bande `b` à partir de `b·64` dans le segment de chaque roue) et `BrushSlidingMask` (`4·bandes` entiers) ; aucune allocation par pas.
- Calcul rapide, **identique au bit** au calcul élément par élément (aucun effet sur les empreintes ni les rejeux). Brosse d'une ligne (IndyCar, adversaires) : `BrushKernels` calcule classe, itérations de Newton et éléments finaux des éléments chargés par blocs de quatre voies fixes (`Vector256<double>`, jamais `Vector<T>`, dont la largeur dépend du processeur). Seules des opérations élémentaires IEEE y figurent (pas de fusion multiplication-addition ni d'estimation d'inverse), et les sommes se font une voie après l'autre dans l'ordre des éléments : même résultat avec ou sans accélération matérielle (contrôlé avec `DOTNET_EnableAVX2=0` et `DOTNET_EnableHWIntrinsic=0`).
- Brosse en bandes (GT3) : la chaîne d'échauffement va d'un élément au suivant et se compose de divisions, racines, `exp` et `log` ; le calcul par voies n'y gagne rien sur un Ryzen 7 5700X (mesuré), elle reste scalaire avec des raccourcis exacts. Un élément sous `(limite · (1 − 10⁻⁹))²` saute racine carrée, exponentielle et division de classe (la racine arrondie est monotone). Un élément dont la température, décalée au plus du décalage WLF de sa vitesse de glissement, reste dans la fenêtre optimale saute logarithme et facteur de température. `fastKernels: false` (constructeur) donne le calcul de référence, que les tests de la brosse comparent au bit au calcul rapide sur un balayage (charge, vitesse, glissement, carrossage, pression, eau, surfaces, hauteur de sol par bande, 1 à 32 éléments).

### Pneu à plat : plancher du facteur d'adhérence (estimation)

Avec les termes des trois GT3 (latéral 0,06 et −1,0), `1 + p_p3 dp + p_p4 dp²` s'annule à `dp = −0,94` et vaut exactement 0 à pression relative 0 (`dp = −1`), puis devient négatif : la loi de MF-Tyre 6.1 n'est identifiée que près de la pression nominale (de l'ordre de ±30 %), pas à plat. Un pneu à plat ne perd pas toute adhérence (carcasse écrasée, flanc et talon posés sur la route, empreinte élargie). `TirePressureLaw.FlatGripFloor` = 0,15, valeur de la loi longitudinale des GT3 à `dp = −1` (1 − 0,05 − 0,8), s'applique aux deux axes. **Estimation, pas une mesure** ; inchangé au bit près tant que la loi dépasse 0,15 (toute pression ordinaire).

### Empreinte en largeur et adhérence locale (deuxième vague, chantier « empreinte »)

Deux clés d'essieu facultatives de `physicsModel`, sans effet pour l'IndyCar (clé absente = ancien calcul **au bit près** ; `ribs` = 1 sans `localFriction` = ancien calcul aussi) et pour les adversaires (une ligne de 10 éléments, sans adhérence locale : `SimulationSetup.BrushElements`). Activées sur les trois GT3 (5 bandes). Code : `DiscreteBrushModel.Bands.cs` (`StepBands`) ; contrat et valeurs d'usine : `PhysicsModelContactPatchSpecs`, `PhysicsModelLocalFrictionSpecs` ; schéma `content/vehicles/vehicle.schema.json`.

**`contactPatch`** : `ribs` bandes impaires (1 à 7) côte à côte sur la largeur du pneu (`tires.<essieu>Model.widthMeters`), chacune une ligne de 32 éléments avec sa charge, sa demi-longueur, son glissement et ses raideurs `c_p / ribs`. Newton reste 2×2 sur la carcasse commune, sommé sur toutes les bandes (6 itérations au plus, arrêt sous 10⁻⁹ m/s) ; la classe (adhérent, glissant) et la limite de chaque élément sont évaluées une fois par pas.

- Charge et demi-longueur par bande : sous le pneu penché, la bande à la distance `d` du côté intérieur s'écrase de `δ_b = δ + d (γ − γ_opt)` (le carrossage `γ` est relatif au sol, `camberOptimumRad` est le carrossage de charge uniforme) ; sa part de charge est proportionnelle à `δ_b`, sa demi-longueur `√(2 r δ_b)`, sans paramètre. Le profil de pression la multiplie par `1 + k dp (1 − 3η²)/2` (`pressureCrownPerDp`, `η` ∈ [−1, 1] sur la largeur : centre chargé si gonflé, épaules si sous-gonflé). Une bande à `δ_b ≤ 0` décolle. Hauteur du sol sous chaque bande (vibreur, bord) : **non fait**, la donnée n'arrive pas au pneu sans requête de terrain par bande.
- Glissement par bande dû au pivotement : `v_sx(y) = v_sx + ω y`, `v_sy(x) = v_sy − ω x`, avec `ω = s_lacet ω_caisse·n + s_γ (Ω sin γ)` (`ω_caisse·n` : vitesse angulaire de la caisse projetée sur la normale du sol ; `Ω sin γ` : rotation propre d'un pneu penché, signe + à gauche pour un carrossage rentrant, − à droite). Les échelles sont `spinSlipScale` (lacet) et `camberSpinScale` (carrossage). Le lacet de l'empreinte dû à la rotation du pivot de direction n'est pas ajouté (déjà porté par la torsion de carcasse à l'arrêt).
- Moment : `M_z = Σ (x_i f_iy − (y_b + e*_y + δ_iy) f_ix)` : le bras latéral `y_b` de chaque bande s'ajoute à celui de la carcasse.
- Puissance de glissement par bande : la puissance de chaque bande (éléments glissants, `f · v_s local`) se répartit sur les trois bandes thermiques par interpolation linéaire et alimente la bande correspondante de `TireSpatialState.IntegrateLayers` (accumulateur `PhysicsModelState.TireLaneSlipJoules`, vidé à chaque intégration de 4 ms) ; sans énergie de bande, répartition historique.

**Pas de double compte avec les termes empiriques** (règle) : quand `contactPatch` est présent,

| Terme empirique | Ce que les bandes produisent seules | Règle |
|---|---|---|
| `camberThrustPerRad` (poussée) | la rotation propre `Ω sin γ` crée par la brosse un effort latéral vers l'intérieur (roue gauche, γ > 0 : vers −Y) | multiplié par `1 − camberThrustEmergentShare` ; **1 sur les GT3** (la poussée vient des bandes) |
| `camberAligningMomentArmMeters` (moment) | le couple de pivotement `−Σ y f_x` et le bras `x f_y` de cette poussée | multiplié par `1 − camberMomentEmergentShare` ; **1 sur les GT3** |
| `camberCurvaturePerRad2` (perte de μ) | charge inégale × sensibilité à la charge par bande `n` : perte `½ n (1 − n) Var(y)/δ² (γ − γ_opt)²` | courbure empirique réduite de ce terme (`max(0, k − …)`), calculé à chaque pas ; `bandLoadSensitivity` = 0,15 donne, à 5 bandes, une courbure émergente d'environ 0,7 sur les 5 empiriques |

Calcul fermé (script hors dépôt `artifacts/campagne/ressenti-rf2/calculs/empreinte/`, port de `StepBands` en Python) : la brosse pure donne une poussée de carrossage `C_γ` de 2,7 à 3,3 `F_z`/rad sur les six essieux des GT3, soit dix fois la valeur empirique 0,3 sur laquelle les voitures sont réglées. Pour garder le niveau (neutralité, règle 7 de la campagne), `camberSpinScale` est calé à 0,090–0,111 selon l'essieu (estimation) ; `1,0` donne la brosse pure, à essayer en jeu.

**`localFriction`** : le μ de chaque élément devient `μ_i = μ · T(T_contact − ΔT(v_i)) · g(v_i)` avec :

- `T_contact` = température de surface de la bande (les trois bandes thermiques interpolées sur les bandes, secteur au contact pondéré 1, 0,15, 0,15) + échauffement éclair de l'élément ;
- échauffement éclair : diffusion en racine du temps dans la gomme (loi de `TireEmissionModel` : effusivité de la gomme 700, du bitume 1 300 J/(m²·K·√s), `β = 0,35`) ; la chaleur déposée par les éléments glissants en amont (`f · v_i / (largeur de bande · vitesse de défilement)`, J/m²) donne `ΔT = 2β/(e√π) · Q/√t` (`t` : temps depuis l'entrée dans l'empreinte, 0,2 s au plus), évalué en un seul passage du bord d'attaque vers l'arrière, sans itération ;
- courbe maîtresse WLF (Williams, Landel, Ferry, 1955 ; constantes « universelles » `C1 = 8,86`, `C2 = 101,6 K`) : au-delà de `v₀ = 2 m/s` (estimation), glisser plus vite déplace la fenêtre de température optimale vers le haut de `ΔT = C2 L/(C1 − L)`, `L = log10(v/v₀)` (environ 13 K par décade, plafonné à 25 K) ; `T(·)` est le facteur de température du pneu (fenêtre optimale, perte à froid, perte à chaud : `TireGripMath.TemperatureGrip`) ;
- `g(v_i) = κ + (1 − κ) exp(−v_i/v_ref)` : la chute de glissement de l'ancien calcul, avec la vitesse locale de l'élément (pivotement compris) ; `κ` reste la borne basse.

Le solveur ne passe plus le facteur de température global au pneu (il ne garde que l'usure) quand `localFriction` est présent : la température n'est comptée qu'une fois. Effet : à chaud, une glissade chauffe l'élément en aval et perd de l'adhérence, qui revient quand l'élément refroidit (la surface de la bande refroidit à la sous-cadence de 4 ms) ; à froid elle en regagne. À 17 m/s sur la GT3 R avant (calcul fermé), la glissade à 10° change l'effort latéral de −1,0 % (bande à 98 °C), −1,8 % (108 °C) et +1,8 % (45 °C).

**Neutralité mesurée** (port Python, 5 bandes, carrossage statique des GT3, pression nominale, 17 m/s, `camberSpinScale` calé, parts émergentes à 1) : `F_y` max (moyenne des deux signes de dérive) −0,01 % à −0,04 %, angle de pic identique (5°), raideur de dérive (±1°) −0,02 % à −0,08 %, `M_z` impair à 2° −0,3 % à +0,3 % ; `F_y` max d'un seul signe ±0,7 à ±1,1 % (la poussée de carrossage s'ajoute d'un côté et se retranche de l'autre). Dans la fenêtre de température, `localFriction` redonne l'effort de l'ancien calcul à moins de 0,1 % (échauffement coupé) ; échauffement actif au point nominal : −0,7 % au plus (angle de 12°). Évolution de `M_z` (couple au volant, roue gauche de la GT3 R avant, γ statique 0,04) : partie impaire en la dérive inchangée (−42,2 → −42,3 N·m à 1°, −40,1 → −40,2 à 2°, −21,4 → −21,5 à 3°) ; partie paire due au carrossage +1,9 → −8,9 N·m (le moment de pivotement de la brosse l'emporte sur le bras de la poussée ; opposé et symétrique sur la roue droite, il s'annule sur la crémaillère en ligne droite) ; **nouveau** : lacet de l'empreinte de 0,5 rad/s à 30 m/s et 2° de dérive, `M_z` −44,5 → −53,3 N·m (+20 %), `F_y` −1,2 %. À contrôler en jeu : couple au volant en virage et en ligne droite sur dévers.

**Coût** (non mesuré, aucun banc lancé) : 5 bandes × 32 éléments par roue (160 éléments actifs, contre 32), dont par élément et par pas : deux transcendantes (`Exp`, `Log`), un `Sqrt` de classification ; la boucle de Newton ne lit que des tableaux compacts, sans `Exp` ni `Log`, avec arrêt anticipé. Cible : 4 roues sous 120 µs par pas. Pas de `Vector<double>` : la largeur du vecteur dépend du processeur et l'ordre des sommes changerait les derniers bits d'une machine à l'autre (déterminisme). À mesurer au banc (`-Palier bench`).

## Ceinture du pneu

Facultative (`physicsModel.<essieu>.belt`), modèle à anneau rigide de Pacejka (*Tire and Vehicle Dynamics*, 3e éd., chap. 9 ; SWIFT), implémentée par `TireBeltModel` (`Components/Tires/`) et `VehicleSimulator.Belt.cs`. Une clé absente laisse le pneu quasi statique d'avant, au bit près. Les trois GT3 l'activent ; les adversaires (brosse réduite, `SimulationSetup.BrushElements`) n'en ont jamais, quelle que soit la clé. But : porter par la physique le grain de la route, les dents de vibreur, les cycles d'ABS et le début de blocage ou de patinage, sans effet ajouté au volant.

- **Masses prises, jamais ajoutées** : `massShare` (part de la masse non suspendue de l'essieu) et `inertiaShare` (part de l'inertie de roue `tires.<essieu>Model.inertiaKgM2`). La jante garde `J_r = J (1 − inertiaShare)` ; l'inertie totale de la roue ne change pas.
- **Rotation relative ceinture/jante** (`rotation`) : deux vitesses par roue, `ω_r` (jante) et `ω_b` (ceinture), reliées par un ressort de torsion `k` et un amortisseur `c` (`k = J_e ω², c = 2 ζ J_e ω`, `J_e = J_r J_b / J`). Le couple moteur et le frein agissent sur la jante ; le couple de contact `F_x r` freine la ceinture ; la vitesse de bande donnée à la brosse (`treadSpeed`) est `ω_b r_e`. L'ABS, l'antipatinage, les différentiels et la télémétrie lisent la jante (`_wheelAngularSpeed`), comme un vrai capteur. Intégration : règle du trapèze (Newmark à accélération moyenne), stable quel que soit le pas, sans amortissement numérique, la dérivée de l'effort de brosse (`c_patch dt r²`, réduite par la part qui glisse) prise implicitement ; la résistance au roulement et le frein, dissipatifs, sont retranchés ensuite de la jante seule sans jamais renverser sa vitesse (à l'arrêt, frein serré, la jante est tenue et la ceinture se vide : ni dérive ni vibration entretenue).
- **Souplesse statique comptée une fois** : le ressort ceinture/jante est en série avec la carcasse de la brosse. Sa part `α = c_x r² / k` de la souplesse longitudinale du manifeste lui est retirée : le solveur remplace la raideur de carcasse longitudinale de la brosse par `c_x / (1 − α)` (série : `1/c_patch + r²/k = 1/c_x`), et la raideur totale publiée à la chaleur de carcasse reste `c_x`. La fréquence de rotation ne peut donc pas descendre sous `√(c_x r² / J_e) / 2π` (environ 65 Hz sur les GT3 : refus au chargement avec un message si `α ≥ 0,9`).
- **Vertical, longitudinal, latéral, lacet** (`vertical`, `longitudinal`, `lateral`, `yaw`) : transmissibilité du contact au moyeu, `F_h = F_c − m Δv / dt`, où `Δv` vient de l'oscillateur (masse `m` de la ceinture, ressort et amortisseur de fréquence et d'amortissement donnés ; lacet : inertie `J_b / 2`, anneau tournant autour d'un diamètre). Intégration exacte du pas (matrice de transition précalculée, recalculée si le pas change, effort constant sur le pas) : fréquence et amortissement retrouvés à toute cadence. Gain statique exactement 1 (au régime établi `Δv = 0` : `F_h = F_c`, la charge au sol et l'équilibre au repos ne changent pas) ; l'impulsion du pas est celle du contact, la quantité de mouvement de la ceinture est bilantée, l'énergie sans entrée ne croît jamais. Un contact qui reprend amorce les modes à l'équilibre statique (pas de sonnerie de départ) ; une perte de contact les relâche (énergie dissipée) ; `Reset` et `ResetVehicle` les remettent à zéro. Aucune souplesse statique n'est ajoutée : seule la dynamique (couplage en boucle ouverte, le déplacement de la ceinture ne modifie pas la cinématique du contact).
- **Pivots et direction** : les efforts longitudinal et latéral reçus par le moyeu (donc ceux qui font tourner les pivots, `LongitudinalForcePivotMomentNm`, `LateralForcePivotMomentNm`, `NormalForcePivotMomentNm`, `RackMoment`) et le moment de lacet (`SteeringPivotMomentNm`) passent par leurs modes.
- **État** : `TireBeltState` (11 flottants par roue : enroulement, vitesse de ceinture, quatre modes déplacement/vitesse, drapeau d'amorçage), écrit à la fin du bloc de `PhysicsModelState`.
- **Valeurs des GT3** (estimations, aucune mesure de ces pneus) : `massShare` 0,12 (environ 4,4 kg sur 37 kg) et `inertiaShare` 0,35 (cohérent avec un anneau de 4 à 5 kg au rayon de la roue) ; rotation 80 Hz, ζ 0,10 ; vertical 85 Hz, ζ 0,15 ; longitudinal 85 Hz, ζ 0,10 ; latéral 70 Hz, ζ 0,10 ; lacet 60 Hz, ζ 0,12. Ordre de grandeur de la littérature publique sur les modes d'un pneu de tourisme (quelques dizaines de hertz à 100 Hz : Pacejka chap. 9 ; Zegelaar, thèse de Delft 1998), valeurs non relues dans ces ouvrages pour ces pneus, relevées pour un slick de course aux flancs raides : estimations. La rotation est tenue au-dessus de 65 Hz par la raideur de carcasse du manifeste.
- **Intégration de la rotation** : le trapèze déplace une fréquence propre de `(2/Δt) atan(ω Δt/2)/ω − 1` (−2 % à 80 Hz et 1 000 Hz, −10 % à 400 Hz) et l'amortissement de −4 % ; la raideur statique n'est pas modifiée. Script de stabilité fermé (roue, ceinture, brosse linéarisée, 0 à 90 m/s, freinage bloqué, arrêt) : `artifacts/campagne/ressenti-rf2/calculs/ceinture/stabilite_ceinture.py` ; rayon spectral maximal 0,9973 (400 Hz), 0,9984 (1 000 Hz), 0,9991 (2 000 Hz), stable aussi avec une dérivée de brosse nulle.

## Déformation visuelle

Le pneu se déforme à l’écran (écrasement de la bande, gonflement du flanc, décalage latéral et longitudinal de l’empreinte, inclinaison sur vibreur ou carrossage). Cette déformation est **purement visuelle** : elle ne change aucun effort, aucun état ni `TireDeflectionMeters`. Le HUD en reprend la forme (voir plus haut) au lieu de lire `TireDeflectionMeters`.

### Contrat `TireDeformation`

[`Contracts/TireDeformation.cs`](../src/RacingGame.Physics/Contracts/TireDeformation.cs). Seul point de contact entre le modèle de pneus et le rendu, exprimé en grandeurs géométriques et non en grandeurs propres aux brosses. Un `TireDeformationSet` (AVG, AVD, ARG, ARD) traverse `VehicleRenderSnapshot.TireDeformations` (avec `HasTireDeformations`) puis `VehiclePresentation.TireDeformations`, interpolé par `VehiclePresentationInterpolator`. Un solveur qui ne publie rien (présentation `null`) donne des pneus au repos, sans erreur.

| Champ | Unité | Sens |
|---|---|---|
| `InContact` | — | Roue au sol ; sinon la cible visuelle est nulle. |
| `RadialDeflectionMeters` | m, ≥ 0 | Écrasement de la bande au centre de l’empreinte. |
| `LateralDeflectionMeters` | m, signé | Décalage de l’empreinte par rapport au plan de jante, le long de +Y. Positif quand le sol pousse le pneu vers la gauche. |
| `LongitudinalDeflectionMeters` | m, signé | Décalage de l’empreinte par rapport au moyeu, le long de +X. Positif en traction. |
| `GroundInclinationRad` | rad, signé | Inclinaison du sol autour de X, carrossage relatif au sol compris. Positive quand le sol monte vers +Y. |

Repère de roue (ISO 8855) : X vers l’avant de la roue, Y vers la gauche le long de l’axe, Z vers le haut dans le plan de la roue. Il suit le braquage et le carrossage mais pas la rotation de la roue, et garde les mêmes signes aux quatre roues (pas de miroir gauche/droite). Signes de référence : en virage à gauche, `Lateral > 0` sur les roues chargées ; au freinage, `Longitudinal < 0` ; vibreur à gauche de la roue, `GroundInclination > 0`.

### Estimation actuelle

[`BrushTireDeformation`](../src/RacingGame.Physics/BrushTireDeformation.cs), seul code qui connaît les brosses. Le radial reprend la déflexion radiale publiée. Les décalages suivent la théorie de la corde tendue : `Δy = Fy / k_y` avec `k_y = Cα / σy` (raideur de dérive sur longueur de relaxation latérale, celle du pas courant), et `Δx = Fx / k_x` avec `k_x = Cκ / σx` (raideur de glissement longitudinal sur la demi-longueur d’empreinte, au moins 0,05 m). Sans longueur de relaxation, `σy` vaut 0,25 m. Chaque décalage est borné à ±0,05 m, l’inclinaison `−asin(n·Y)` à ±0,3 rad. Sans contact ou sans charge, le résultat est `default`. Ces raideurs ne servent qu’à la visualisation et ne rétroagissent jamais sur les efforts.

### Moteur visuel

[`TireDeformationVisualizer`](../src/RacingGame.Physics/Presentation/TireDeformationVisualizer.cs) (sans Godot) mesure la géométrie du pneu sur son maillage (`TireVisualGeometry` : rayon extérieur R, rayon de jante Rb, demi-largeur), applique les gains, les bornes (`maxDeflectionFraction` de la hauteur de flanc, 0,2 rad d’inclinaison) et un lissage exponentiel d’affichage, puis fournit le déplacement de référence de chaque sommet. `TireDeformation.gdshader` en est le jumeau GLSL ; `VehicleTireDeformation` convertit les paramètres dans le repère local de chaque maillage et alimente les uniformes d’instance. Réglages dans `visual.tireDeformation` du manifeste ([référence](../content/vehicles/README.md#référence-des-champs)).

Valeurs de la Porsche 911 GT3 R (992), mesurées par les scénarios headless (`TireDeformationScenarios`) : latéral AVD en virage à gauche à 25 m/s : +3,6 mm ; pic radial AVG sur un vibreur de 30 mm à 150 km/h : 15,4 mm contre 11,3 mm en statique ; raideur latérale effective `k_y` ≈ 618 kN/m. La déformation est donc discrète aux gains par défaut ; `lateralGain` permet de l’accentuer sans toucher à la physique.

### Brancher un autre modèle de pneus

Écrire un producteur qui remplit un `TireDeformationSet` dans le snapshot (`VehicleRenderSnapshot.TireDeformations`, `HasTireDeformations` à vrai) à partir de son propre état, en respectant le repère et les signes ci-dessus. Rien ne change côté rendu : `TireDeformationVisualizer`, `VehicleTireDeformation` et le shader ne référencent que le contrat. Le contrôle de découplage vérifie par `rg` que ces trois fichiers ne citent ni `VehicleSimulator`, ni `BrushTireModel`, ni `BrushTireDeformation`, ni les types de télémétrie ou de surface, et que `BrushTireDeformation.cs` ne cite ni `Presentation` ni `Godot`.

### Limites du rendu et essais restants

Limites assumées : le shader ne recalcule pas les normales : l’ombrage de la bande aplatie garde celles du pneu rond. Il ne reproduit que l’albédo, la rugosité, le métal, la normal map et `uv1` du `StandardMaterial3D` d’origine ; l’émission, la texture de métal et les couleurs de sommet sont ignorées, donc un pneu qui en dépend n’est pas adapté. Le composant est attaché après le `Reparent` de `BuildWheel` (`VehicleView`), quand les nœuds sont à leur place de repos.

Essais en jeu restants (non couverts par les scénarios) : vue extérieure en virage rapide (flanc extérieur avant écrasé et décalé, sans scintillement quand la roue tourne) ; vibreurs (écrasement bref, pneu qui ne traverse pas le vibreur) ; arrêt (légère assise, pas d’enfoncement de la bande dans la route, sinon comparer la hauteur du moyeu visuel à `R − δ`) ; ombres et rétroviseurs (pas d’artefact) ; gains (`lateralGain` 2 à 3 si l’effet est trop discret, puis retour à la valeur retenue).

## Plats

Un blocage ou un glissement prolongé use toujours la même portion de bande. Le plat qui en résulte revient au contact une fois par tour de roue et se ressent dans le volant et la caisse. Il a son propre état, `TireFlatSpotState` (64 cases par roue), parce que les 8 secteurs de `TireSpatialState` sont trop grossiers pour un plat, plus grand que l’empreinte (environ 33°).

**Formation.** Pendant chaque pas en contact, l’énergie de glissement `tireSlipHeating × dt` est déposée sous l’empreinte, sans la flexion de carcasse : seule la puissance de glissement use la bande. La profondeur ajoutée vaut `énergie (MJ) × flatSpotDepthMmPerMJ × surface de référence / surface d’empreinte`, le dernier facteur valant 1 pour la surface nominale. Le profil est borné à `flatSpotMaxDepthMm`. Seule la partie non uniforme est conservée : l’usure uniforme reste gérée par le modèle d’usure existant, et un tour complet de glissement ne crée aucun plat. Sans roulement hors contact, aucun dépôt ; `flatSpotDepthMmPerMJ` à 0 n’appelle même pas le dépôt.

**Contact.** Le déficit de rayon moyen sur l’empreinte (`MeanDeficitMeters`, nul sur un tour) est appliqué au pas. Quand le plat passe sous l’empreinte, la déflexion diminue : la charge normale, le rayon sous charge et les efforts du pneu varient une fois par tour. La masse non suspendue et l’amortissement du pneu filtrent naturellement ce choc. Une roue bloquée à l’arrêt sur son plat reste stable et la voiture reste posée.

**Plat profond sous l'empreinte.** Au-delà de 0,02 mm de profondeur (`TireFlatSpotState.LocalDepthMeters`, moins de 0,5 % de l'écrasement d'une roue chargée), le plat agit aussi localement, sur toutes les voitures (GT3 en bandes, IndyCar et adversaires à 10 éléments en une ligne) :

- *Rayon local, pression et longueur d'empreinte.* Chaque élément de la brosse lit le profil à l'angle matière qu'il occupe (le matériau à l'abscisse `x` de l'empreinte est celui du centre moins `x / R` ; le bord d'attaque arrive le premier au centre), moyenné sur l'arc balayé pendant le pas. Son poids de charge devient `max(0, (1 − ξ²) + (déficit moyen − déficit local) / écrasement)` : l'écrasement local suit le rayon local, l'élément sur le plat porte moins, ceux d'à côté plus, et la gomme décollée par un plat profond raccourcit l'empreinte chargée. La charge totale reste celle du solveur (déjà réduite du déficit moyen) : seule sa répartition change, donc les efforts et le moment d'auto-alignement varient une fois par tour de roue, sans aucune vibration ajoutée. Les 64 cases de 0,098 rad suffisent à 300 km/h et 1 000 Hz parce que la lecture est une moyenne exacte sur l'arc (0,25 rad par pas) et non un point : aucune case n'est sautée, la somme des arcs d'un tour vaut l'intégrale du profil à 10⁻⁴ près quelle que soit la phase (un échantillon ponctuel varie de 1 à 720 sur le même cas de test).
- *Chaleur locale* (modèle thermique à trois nœuds seulement). La part `profondeur de la case / flatSpotMaxDepthMm` de la chaleur de glissement du pas (85 % de l'énergie de glissement) est détournée du modèle thermique vers la case : la gomme amincie retient la chaleur dans une capacité réduite (jusqu'à 25 % de celle d'une case), donc se surchauffe. Chaque case cède ensuite sa chaleur à la masse de bande (`surfaceToBulkWPerC / 64`, le reste de la bande) et à l'air (`surfaceAirWPerC / 64`), en solution exacte du pas (stable à tout pas). L'énergie se conserve : `détourné = stock + masse + air`, à 10⁻⁴ près. La chaleur détournée n'est plus comptée dans l'intégration des couches, jamais deux fois. Aucune surchauffe sans plat de 0,02 mm.
- *Adhérence locale.* La surchauffe de la case (bornée à 150 K) s'ajoute à la température de l'élément : avec l'adhérence locale (GT3), elle entre dans la loi de température de chaque élément ; sans elle (IndyCar, adversaires), le facteur de l'élément est le rapport de la loi de température à la température moyenne du pneu augmentée de la surchauffe et à celle de la température moyenne. Un plat chaud passe donc sous l'empreinte avec moins d'adhérence, au-delà de la fenêtre optimale.
- *Neutralité et coût.* Sans plat de 0,02 mm, aucune de ces lectures n'a lieu : même bits qu'avant (aucun appel supplémentaire, 124 empreintes de référence sur 153 inchangées, les 29 autres sont les manœuvres qui bloquent ou patinent). Les constantes (seuil 0,02 mm, capacité résiduelle 25 %, borne 150 K, répartition 85 %) sont des estimations de simulation, pas des mesures. L'état (`_heatJ`, surchauffe, cumul, profondeur relevée) est dans l'instantané. Coût mesuré sur le banc (`BrushCostBench`, fenêtres alternées, machine chargée) : sous le bruit de mesure (±4 %) pour une roue GT3 portant un plat de 2 mm sous l'empreinte (32 éléments, environ 13 µs par appel) ; environ +0,5 µs par appel pour l'IndyCar (2 µs par appel) ; environ +0,1 µs pour un adversaire à 10 éléments. Une lecture n'a lieu que quand l'arc de l'empreinte recouvre une case creusée ; nul sans plat.

**Ressenti.** Le plat passe par les chemins existants : la composante « route » du FFB (variation de charge au-dessus de 4 Hz, voir [force-feedback.md](force-feedback.md)) et les vibrations de l’habitacle (`SuspensionForceNewtons`). Aucune composante artificielle n’est ajoutée.

**Calibrage Porsche 992 GT3 R** (estimé, sans donnée constructeur) : 4,5 mm/MJ et 3 mm de plafond, identiques aux deux essieux (et sur l’AMG et la Cup). Mesures headless :

| Cas | Résultat |
|---|---|
| blocage franc de 0,5 s à 180 km/h | plat de 0,336 mm (cible 0,2 à 0,5 mm) |
| blocage de 1,5 s | plat de 1,147 mm (cible au moins 1 mm) |
| ABS au niveau par défaut, tour d’Imola de l’IA | plat maximal de 0,012 mm (seuil 0,05 mm) |
| coût à 4 000 Hz, freinages et accélérations alternés | environ 5 % du temps de pas (échec au-delà de 7 %) |

Le plat agit sur le contact, sur l’essieu avant comme sur l’arrière. Sur la Porsche, le plat n'a aucun gain du manifeste : le signal est physique (environ 0,002 N·m au volant par mm de plat à la fréquence de roue, environ 19 Hz à 150 km/h), amplifiable par le curseur « Charge et route ». Le détail est dans [force-feedback.md](force-feedback.md) et dans [SPECIFICATIONS de la Porsche](../content/vehicles/2024_porsche_992_gt3_r/SPECIFICATIONS.md).

**Affichage.** `VehicleRenderSnapshot.TireFlatSpotDepthMm` (mm, AVG/AVD/ARG/ARD) est publié à chaque pas. Le HUD l’affiche sur la ligne d’usure au-delà de 0,1 mm (orange) ; le tableau de bord passe au rouge au-delà de 0,3 mm.

**Limites assumées.** Le plat profond agit sur la répartition de la charge et la chaleur locale, mais pas sur la largeur de l'empreinte ni sur l'usure locale de la gomme ; la chaleur locale n'existe que dans le modèle thermique à trois nœuds (les quatre voitures livrées l'ont). La phase de rotation visuelle n’est pas celle du solveur, donc le plat ne se voit pas à l’écran. Le changement de pneus au stand n’est pas encore modélisé. Scénarios : `TireFlatSpotScenarios` et `TireFlatSpotLocalScenarios` (voir [`tests/README.md`](../tests/README.md)).

## Émissions : fumée, vapeur, projections

`TireEmissionModel` (sortie seule : aucun effort, aucun état du solveur n'en dépend) donne par roue, à chaque pas, des débits massiques en kg/s lus dans `WheelTelemetry.Emission` (`TireEmissionRates`) et cumulés en `double` depuis le dernier `Reset`. Une roue sans contact a des débits nuls et des cumuls figés. L'appel suit l'échauffement du pneu dans `ComputeTireForces` ; la puissance de glissement est `tireSlipHeating`. Pour chaque entrée de l'empreinte (poids `w`), le débit total est Σ w · débit.

Notations : `A = L·l` aire de l'empreinte, `V_g` vitesse de glissement du sol sous la roue, `P` puissance de glissement, `h` hauteur d'eau (sur `TarmacWet`, au moins `waterDepthMeters` du profil).

**Surfaces de gomme** (bitume sec, mouillé, vibreur) : `β = e_g / (e_g + e_s)` ; avec de l'eau, renouvellement `V_r = max(V_g, L/τ)`, `ṁ_w = ρ_w·h·l·V_r` ; l'eau prend d'abord la chaleur sensible jusqu'à 100 °C dans la couche que la chaleur atteint pendant la traversée, `δ = min(h, √(π·α_w·L/V_r)/2)`, soit `P_s = ρ_w·δ·l·V_r·c_w·(100 − T_amb)` ; vapeur `clamp((P − P_s)/E_v, 0, ṁ_w)`, gerbe `ρ_w·h·l·V_g − vapeur` et puissance sèche `P − P_s − ṁ_w·E_v`. En roulant, `P_s` dépasse la puissance de glissement : pas de vapeur au patinage ni au blocage à grande vitesse, seulement au burnout à l'arrêt ; température éclair `T_f = T_bande + 2·(β·P_sec/A)·√(t_c/π)/e_g`, `t_c = min(L/|vitesse de bande|, 0,2 s)` ; fumée `smoothstep(200, 320 °C, T_f) · β · P_sec / E_abl`.

**Sols** (herbe, gravier, sable, terre) : matière arrachée `P/E_sol + ρ_sol·d·l·|vitesse de bande|` ; poussière `f·ṁ` avec `f = f_fine·exp(−h/0,2 mm)`, projections `(1−f)·ṁ` ; gerbe `ρ_w·h·l·V_g` si `h > 0`.

| Constante | Valeur | Constante | Valeur |
|---|---|---|---|
| `e_g` | 700 W·s½/(m²·K) | `E_abl` | 4 MJ/kg |
| `ρ_w`, `τ` | 1 000 kg/m³, 4 s | `E_v` | 4 186·(100 − T_ambiante) + 2,257 MJ/kg |
| `λ` (levée) | 0,25 | `t_max` | 0,2 s |

| Surface | Famille | `e_s` | `E_sol` J/kg | `ρ_sol` kg/m³ | `d` m | `f_fine` |
|---|---|---|---|---|---|---|
| bitume sec / mouillé | gomme | 1 300 | | | | |
| vibreur | gomme | 1 500 | | | | |
| gravier | sol | 700 | 5 000 | 1 600 | 5e-5 | 0,03 |
| terre | sol | 900 | 8 000 | 1 400 | 3e-5 | 0,15 |
| herbe | sol | 1 000 | 15 000 | 900 | 5e-6 | 0,01 |
| sable | sol | 500 | 3 000 | 1 550 | 5e-5 | 0,05 |

Vitesse d'éjection (monde ISO) : `−glissement·avant + vitesse latérale·gauche + λ·|vitesse de bande|·haut`. Scénarios `TireEmissionScenarios` (« émissions : … »).

### Publication

Chaque pas publie par roue (`TireEmission`, `TireEmissionSet`) les masses cumulées depuis le `Reset` (fumée, vapeur, gerbe, poussière, projections), la vitesse d'éjection du dernier pas, la surface dominante de l'empreinte et le contact. Les compteurs ne décroissent jamais pendant un essai et valent Σ débit · dt de la télémétrie ; l'interpolateur rend ceux du plus récent échantillon. Remplissage sans allocation dans `VehicleSimulator.Readout.cs`. Scénario « émissions : publication des compteurs ».

**Limite connue.** La température de bande est la moyenne du pneu, qui monte lentement : à froid, un burnout de quelques secondes reste sous le seuil de 200 °C et ne fume pas ; le scénario part de pneus à 100 °C et retient la voiture.

## Limites

Les sources publiques ne livrent pas les courbes de friction, capacité thermique, refroidissement, inertie thermique, usure ou rigidité de carcasse des pneus exacts. Ces paramètres nécessitent calibration avec des données d’essais. Les années et marchés d’homologation peuvent modifier les montes. La taille de pneu ne détermine pas le composé.
