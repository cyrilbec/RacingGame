# Modèle de pneus

Ce modèle est une approximation de simulation et ne prétend pas reproduire LMU ni les calibrations des constructeurs. Les mesures affichées sont des indicateurs, pas une télémétrie instrumentée.

## Dimensions et usage des montes

| Véhicule | Montage retenu | Type / usage | Statut et confiance |
|---|---|---|---|
| Porsche 911 GT3 R (992) 2024 | AV 300 mm, AR 310 mm, rayon 347,5 mm (valeurs du manifeste) | pneu slick de course GT3 | Dimensions du manifeste `vehicle.json`; ni marque ni composé fixés ici. Confiance moyenne pour la taille, faible pour le reste. |

Source : dimensions et masses du manifeste de la Porsche.

## Réglage de simulation

La fiche compacte `tools/tire_sheets/porsche_992_gt3r_dry.json` décrit les paramètres du composé et leurs sources. `python -I tools/tire_sheet.py <fiche.json>` produit le fragment `surfaces.tarmacDry`, les courbes Fy/Mz en CSV et les chiffres de raideur et des pics ; `--check <vehicle.json>` compare la fiche au manifeste. Sans valeur de chasse nominale, la règle de pression parabolique de la théorie des brosses donne `trail₀ = a/3`, avec `a` la demi-longueur de l’empreinte.

Pour la fiche Porsche actuelle (charge nominale avant, 3 100 N), à charge relative 1 puis 2, l’outil donne respectivement une raideur Cα de 2 540,9 et 4 579,9 N/°, un pic de Fy à 8,0° et un pic de Mz à 2,7°.

Les réglages thermiques/adhérence sont des valeurs de calibration du jeu, pas des données constructeur. Les valeurs ci-dessous sont estimées et ont une confiance faible. L’inertie estimée du manifeste (`inertiaKgM2` de `frontModel` et `rearModel`) sert à la rotation de chaque roue et à la thermique des freins. Le solveur utilise aussi l’inertie de roue `tires.wheelInertiaKgM2` (1,35 kg·m² par défaut, valeur strictement positive du manifeste) pour la limite de transfert des différentiels, l’inertie ramenée à l’arbre de boîte, la régularisation du glissement à basse vitesse et la résolution implicite de l’adhérence statique. Les raideurs de l’empreinte statique (`tires.staticStiffness` 95, `tires.staticVelocityDamping` 0,85) et la raideur longitudinale par défaut des profils de surface (`tires.longitudinalSlipStiffness` 5,2) se règlent aussi dans le manifeste

- voir [PHYSICS.md](PHYSICS.md#constantes-de-pneu-du-manifeste). La masse de pneu est consignée comme estimation
- la dynamique verticale utilise la masse totale non suspendue et ne lui ajoute pas une seconde masse. La raideur de carcasse règle l’apport de flexion à l’échauffement
- la raideur radiale verticale reste le champ `unsprungWheel.tireRateNPerMeter` du manifeste. Capacité thermique, constante de transfert, pression de référence, fenêtre et usure pilotent le modèle spatial. Les planchers d’adhérence à froid sont de 0.96–0.99
- la sensibilité à la pression est de 0.06–0.12 par bar d’écart.

| Véhicule | Masse / inertie pneu | Carcasse et refroidissement | Pression / fenêtre / sensibilité | Usure |
|---|---|---|---|---|
| Porsche 911 GT3 R | AV 300 mm, 13 kg / 1.55; AR 310 mm, 14 kg / 1.75 kg·m² | AV 250 kN/m, 9.5 kJ/°C, 18 s; AR 265 kN/m, 10.3 kJ/°C, 20 s | 1.95 bar; .09/bar; 65–100 °C; froid .82 | taux .002; perte max 30% |

La résolution de calcul est de 3 bandes (intérieur/centre/extérieur) × 8 secteurs circonférentiels = 24 cellules par roue (96 au total), plus une température de carcasse par roue. Les huit secteurs donnent un compromis entre irrégularités localisées et coût sur un solveur à 400–1000 Hz

- ce n’est pas une mesure de résolution physique réelle. Le modèle utilise une température ambiante fixe de 20 °C
- ses coefficients de refroidissement selon la vitesse et l’eau restent estimatifs. L’état est préalloué
- le scénario dédié mesure les allocations et le coût : 0,0069 ms par pas pour quatre pneus (96 cellules), 0 octet alloué sur 4 000 pas dans cet essai. Le résultat varie selon le processeur. L’écart mesuré à 400/800 Hz sur cinq secondes est de 0,061 °C et 4,47e-5 d’usure. Un instantané de valeur transporte température/usure des 96 cellules sans allocation dans le pas physique. Le HUD place quatre pneus en bas à droite, dans l’ordre avant gauche, avant droite, arrière gauche, arrière droite. Les cellules sont projetées sur un U ouvert vers le haut : les 8 secteurs suivent le contour et les 3 bandes occupent son épaisseur. Pour éviter que la zone de contact tournante ne fasse clignoter le dessin, chaque bande reprend la température maximale de ses 8 secteurs
- la couleur reste ainsi stable sur le contour tout en montrant la bande la plus chaude de chaque zone latérale.
- Le bleu → vert → rouge indique froid → fenêtre optimale → chaud, selon la fenêtre configurée de l’essieu.
- Le U est la vue de côté du pneu (arc de ±80° autour du contact, à l’échelle de la géométrie mesurée sur le maillage) et une petite coupe arrière à sa droite montre la bande, les flancs et la ligne de sol.
- Ces contours viennent de la forme réellement dessinée sur le pneu 3D (`TireShapeParameters`, issue de `TireDeformationVisualizer` avec ses gains, bornes et lissage) à travers `TireHudProfile` (`RacingGame.Physics/Presentation`), qui passe chaque point par `Displace`, le jumeau CPU du shader : écrasement radial, décalage longitudinal (vue de côté), décalage latéral, inclinaison du sol et gonflement du flanc (coupe) sont donc ceux de la voiture.
- Une déformation réelle de quelques millimètres tient dans moins d’un pixel : le HUD multiplie tous les canaux par le même facteur `TireHudProfile.Magnification` (×6, affichage seulement), borné à 60 % de la hauteur du flanc et ±0,35 rad pour l’inclinaison.
- Si le pneu 3D n’est pas déformé (option désactivée, maillage absent), le HUD dessine le pneu au repos avec une géométrie générique (R 0,35 m, Rb 0,23 m, demi-largeur 0,15 m).
- À côté figurent la température moyenne et l’usure globale, définie comme la moyenne des 24 cellules en pourcentage.
- Les températures ou fenêtres indisponibles donnent des couleurs neutres plutôt que des seuils supposés.
- Le HUD n’affiche pas la pression.
- Les plages affichées restent provisoires.

## Modèle d’efforts à brosses

Hors piste, les pics de glissement et fractions de glisse viennent du catalogue de surfaces. Le gravier et le sable ont un pic plus tardif et une faible chute ; l'herbe perd davantage d'adhérence en glisse. Chaque essieu peut multiplier le coefficient par `offTrackGrip` (défaut 1). Les vibreurs utilisent le profil d'asphalte sec ou mouillé multiplié par les facteurs du catalogue. Un sol hors piste mouillé applique son facteur humide dès qu'une profondeur d'eau est présente (sans état d'eau ; avec lui, voir « Humidité continue et aquaplanage »).

La contamination est suivie par roue et surface d'origine. Elle augmente avec la distance et l'énergie de glissement sur les sols meubles ; sur asphalte et vibreur, elle réduit l'adhérence puis décroît exponentiellement avec la distance, plus vite en glisse. Les quantités perdues sont conservées jusqu'à leur consommation par le modèle de dépôt.

Hors piste, les coefficients de pic et de glisse proviennent du catalogue global [surfaces.json](../src/RacingGame.Client/surfaces/surfaces.json), et non du manifeste du véhicule. Les vibreurs utilisent provisoirement le profil d’asphalte correspondant à leur humidité.

`peakSlipAngleLoadExponent` (sans unité, de 0 à 1, 0 par défaut) règle la croissance de l’angle de saturation avec la charge : `α* = α*0 · clamp(Fz/Fz0, 0.2, 3)^n`, borné à 1,2 rad pour un exposant non nul.

Réactivation à 0,3 sur la Porsche essayée au lot S5 du plan [06](plans/archives/06-pneu-physique.md) et **non retenue** (valeur laissée à 0). À 0,3, trois scénarios FFB échouent : virage lent sur sec (le couple ne baisse plus à la limite), anticipation du sous-virage sur sec (le couple ne baisse plus de 20 % avant le pic) et cohérence 400/4 000 Hz (saturation avant 27,1/32,4 N·m, écart de 20 %). Cause : la roue intérieure (peu chargée, angle de saturation réduit) atteint 98,5 % d’utilisation à 4,2° de dérive moyenne alors que l’extérieure, à angle de saturation plus grand, est loin de sa limite

- le couple d’alignement croît encore à cet instant. Variantes de chasse essayées à 0,3 (décroissance `decayExponent` 1,5 / 1,0 / 0,7, `loadExponent` 0,2 / 0), sans aucun scénario réparé (le virage lent sur mouillé échoue aussi dès 1,0) : la chasse seule ne rend pas l’allègement avant la limite. Exposant 0,1 : seul l’écart 400/4 000 Hz échoue (30,7/34,4 N·m, 12 %, pour 10 % + 0,5 N·m)
- 0,2 : virage lent, anticipation (680 ms au lieu de 150) et ABS ressenti échouent. L’écart 400/4 000 Hz de la saturation avant (97 % de sa tolérance à 0) vient de la trajectoire en boucle ouverte, pas de la composante : dès 1,5 s, après le passage de la manette à 100 %, le régime moteur et le glissement longitudinal arrière diffèrent entre 400 et 4 000 Hz et la dérive avant diverge de 9 % à 2 s, amplifiée par la rampe 75-100 % de l’utilisation.

Le couple de direction qui en découle est un **couple d’alignement pur** (38 N·m en virage rapide pour la Porsche). L’allègement à la limite et le rappel au décrochage viennent du seul effondrement de la chasse pneumatique (plus aucune composante synthétique : `GripUtilization` reste de la télémétrie). Voir le [guide du retour de force](force-feedback.md#composantes-physiques).

Le solveur calcule les efforts de glissement avec un modèle à brosses à glissement combiné : la bande adhère au sol à l’avant de l’empreinte, puis glisse à l’arrière quand la contrainte dépasse le frottement local. L’effort latéral et le couple d’auto-alignement viennent de la même empreinte. Quand la zone de glissement grandit, la chasse pneumatique diminue avant que l’effort latéral atteigne son maximum. Le couple au volant monte donc, culmine, puis s’allège avant la limite ; ce signal est celui que l’on recherche dans un simulateur à modèle physique comme rFactor 2. Les équations et les paramètres sont décrits dans [Forces des pneus](../src/RacingGame.Physics/README.md#forces-des-pneus). Le modèle n’utilise ni données ni fichiers de pneus de rFactor 2.

Calibration de la Porsche 911 GT3 R (992) sur asphalte sec, estimée et non mesurée :

| Paramètre | Valeur | Effet |
|---|---|---|
| `lateralGrip` / `longitudinalGrip` | 2,20 / 1,85 (Porsche 992) | Frottement de pic à charge nominale, `loadSensitivity` 0,15 |
| `peakSlipAngleDegrees` | 8° | Raideur de dérive 21,3 μFz/rad (≈ 2,0 kN/° pour 3,1 kN à l’avant) ; 95 % de `Fy` vers 5° |
| `brakeSlip` / `tractionSlip` | κ* 0,16 / 0,13 (traction, plan 31) ; bloqué 0,73, patinage 0,80 | L’ABS (0,12) et l’antipatinage (0,11) agissent à environ 98 % de l’effort maximal |
| `lateralSlidingGripFraction` / `slidingVelocityScaleMps` | 0,80 (slick, plan 31 ; 0,72 avant) / 5 m/s | Un slick garde 85 à 95 % de son effort latéral à 2·α_pic ; valeur de l'effet à 15° et 30 m/s : à confirmer |
| `pneumaticTrail` | 34 mm, `loadExponent` 0,2, `decayExponent` 3 (plan 31 ; 2 avant), glisse −0,12 | Chasse ≈ demi-empreinte de 0,10 m / 3 ; pic de `Mz` à 2,7°, `Mz` à 44 % de son pic quand `Fy` atteint 95 % |
| `lateralRelaxationLengthMeters` | 0,27 m (sec et mouillé) | Retard de carcasse, même carcasse sur les deux surfaces |

Plan 31 (calibrage réel) : les valeurs de ce tableau sont celles du slick sec après recalage (GT3 R ; AMG et Cup : même `lateralSlidingGripFraction` 0,80 et `tractionSlip.peakSlipRatio` 0,13, `decayExponent` 3 pour l'AMG). Les effets chiffrés de la dernière colonne datent d'avant le recalage : à confirmer au banc `--limit`. Le plan 31 n'a modifié aucune loi du solveur : le tableau « Changements du solveur » du journal du plan est vide. Les retouches sont des valeurs de manifeste (profils de pneu, masses, rapports, couples de frein), et `SolverRevision` passe de 3 à 7 pour régénérer les empreintes (aucun code de solveur modifié). Le banc de limite (`--limit`) mesure la forme de ce modèle ; ses cibles sont dans `targets/*.json`.

Sur mouillé, la Porsche garde la même carcasse et donc une raideur de dérive proche du sec, avec un frottement plus faible. L’empreinte sature ainsi plus tôt (`peakSlipAngleDegrees` 6°), conserve 0,82 du pic en glisse et perd son adhérence sur 4 m/s de glissement excédentaire.

Les autres manifestes ont été convertis mécaniquement : l’ancien début de plateau devient l’angle de saturation. Les sols meubles conservent 0,6 du pic en glisse sur 8 m/s, la glace 0,85, et les chasses gardent leur valeur nominale avec `loadExponent` 0,3 et `decayExponent` 2.

### Frontière du modèle d’efforts (`ITireForceModel`)

Le solveur ne connaît la loi d’effort que par `ITireForceModel` ([contrat](../src/RacingGame.Physics/Contracts/ITireForceModel.cs)), appelée pour chaque élément d’empreinte et à chaque pas. Le contrat porte quatre opérations : `LongitudinalSlope` et `LateralSlope` (raideurs initiales par unité de charge limitée par l’adhérence, qui servent aux raideurs de carcasse publiées et à la stabilisation du glissement à basse vitesse), `Evaluate` (glissement longitudinal, tangente de la dérive effective, vitesse de glissement → `NormalizedTireForce` : `X` et `Y` normalisés par `μFz`, saturation de 0 à 1) et `TrailShape` (chasse pneumatique relative à sa valeur à glissement nul). Tout le reste (charge, adhérence de surface, température, pression, usure, relaxation de carcasse, modèle statique à l’arrêt, échauffement) appartient au solveur et ne change pas avec le modèle.

`BrushTireForceModel.Instance` ([adaptateur](../src/RacingGame.Physics/BrushTireForceModel.cs)) délègue à `BrushTireModel` et sert par défaut. Un autre modèle se fournit par `SimulationSetup.TireForceModel` (`null` = brosses) ; il doit être sans allocation et utilisable depuis le thread de simulation. Le contrat de déformation visuelle (ci-dessous) est indépendant : un nouveau modèle n’a pas à le modifier. Scénario : `TireForceModelScenarios.Seam` (adaptateur identique à `BrushTireModel` valeur pour valeur, modèle explicite et défaut identiques bit à bit, modèle injecté appelé et pris en compte).

### Humidité continue et aquaplanage

Avec un `TrackWaterState` (météo non sèche), la hauteur d'eau `h` sous l'empreinte vient de la grille d'eau, une projection par roue et par pas, et l'humidité `w = 1 − exp(−h / H0)` (H0 = 0,28 mm) remplace l'indicateur sec/mouillé. L'asphalte répartit son poids entre le profil sec (1 − w) et le profil mouillé (w) ; la gomme du plan 02 reçoit le même `w` ; le vibreur et le sol hors piste interpolent leurs facteurs de catalogue avec `w`. Sans état d'eau, la règle binaire d'avant reste en vigueur, au bit près.

L'aquaplanage par roue remplace la formule linéaire du profil mouillé : `v_H = 1,76 √p` (p en kPa, pression instantanée), `h_eff = max(0, h − sculptures · bande restante)` (0 pour un slick), `v_on = v_H · clamp((3 mm / h_eff)^0,3 ; 1 ; 2,5)`, portance `λ = smoothstep(0,75 v_on ; 1,1 v_on ; v) · (1 − exp(−h_eff / 1,9 mm))`. Effets : adhérence × `(1 − 0,85 λ)`

- chasse pneumatique du modèle à brosses × `(1 − 0,8 λ)`, ce qui allège le couple d'auto-alignement sans effet ajouté. Un slick à 1,95 bar décolle à 66 km/h sous 3 mm (λ 0,98 à 95 km/h) et à 114 km/h sous 0,5 mm. Sur la Porsche, `λ` publié par roue (`AquaplaningLift01`) à 82 km/h sous 3 mm : 0,66
- le couple d'auto-alignement avant tombe de 91 % et la chasse de 80 % par rapport à un film de 0,05 mm à la même vitesse. Valeurs initiales à calibrer
- scénario `WetGripScenarios`.

### Composés : slick et pneu pluie

`physics.tires.compounds` déclare plusieurs composés par voiture (`default`, `list`) ; le composé est choisi à la création de la simulation (`ToVehicleSpecs(tireCompound:)`, `StageSetup.TireCompound`) et ne change pas en cours de session. Chaque entrée porte son `compound` (caoutchouc par essieu), ses `surfaces` (`tarmacDry`, `tarmacWet`), `treadDepthMm`, `evacuationMm` (hauteur d'eau évacuée par les sculptures à bande pleine, au plus `treadDepthMm`) et `modelOverrides` : seuls les champs cités remplacent ceux de `frontModel` et `rearModel` (les deux essieux). Sans bloc `compounds`, `compound` et `surfaces` forment un composé unique `slick`, identique au bit près ; avec le bloc, ces deux clés de premier niveau sont refusées, comme un nom de composé inconnu. Les specs portent `TireCompoundName`, `EvacuationMeters` et `TreadDepthMeters` ; l'aquaplanage par roue lit `EvacuationMeters`. Une entrée peut aussi porter `squeal`, les seuils de crissement de la gomme ([Crissement des pneus](../src/RacingGame.Audio/README.md#crissement-des-pneus)).

| Composé | Sec (× slick) | Mouillé (μ latéral) | Fenêtre | Surchauffe, usure | Sculptures |
|---|---|---|---|---|---|
| `slick` | 1 | 0,68 (Porsche, AMG) | 65–100 °C | `hotGripLoss` 0,28, `wearRate` 0,002 | 0 / 0 mm |
| `wet` (pneu pluie) | 0,80 | 0,95 (× 1,4) | 40–75 °C | `hotGripLoss` 0,45, `wearRate` 0,006, `heatCapacityJPerC` 6 500 | 3 mm, évacue 1,5 mm |

Les valeurs du pneu pluie sont des estimations de simulation (pas de donnée du manufacturier), identiques sur la Porsche et l'AMG. L'évacuation de 1,5 mm (1,2 mm dans le contrat initial) garde le pneu pluie neuf à λ < 0,1 à 200 km/h sous 1,5 mm d'eau ; usé à 70 %, l'aquaplanage commence bien plus bas (97 km/h). La capacité thermique réduite (6 500 J/°C contre 9 500 à 10 300) fait dépasser 75 °C à la bande du pneu pluie après 120 s d'appui sur le sec, le slick restant dans sa fenêtre. Scénario : `pneus pluie` ([`WetTireScenarios`](../src/RacingGame.Physics.Headless/WetTireScenarios.cs)).

## Carrossage

Le carrossage `γ` est l’inclinaison du pneu vers l’intérieur (rad, positive = haut vers l’axe de la voiture) **par rapport au sol** : `γ = asin(côté · axe_roue · normale_sol)` (côté +1 à gauche, −1 à droite). Il réunit donc la géométrie de suspension (`steering.front.camberRadians` et son gain), le roulis de caisse et le dévers de la piste. Une roue sans carrossage de direction (arrière, ou avant sans bloc `steering`) y ajoute `staticCamberRadians` (positif = haut vers l’extérieur, comme `steering.camberRadians`). Les quatre paramètres suivants sont par essieu (`tires.frontModel`, `tires.rearModel`) ; **à 0 (défaut), le solveur est inchangé au bit près** et la Porsche 992 n’est pas calibrée.

| Paramètre | Rôle | Formule |
|---|---|---|
| `camberThrustPerRad` (rad⁻¹, 0 à 6, défaut 0 ; réel 2 à 3) | poussée de carrossage | `F = −côté · γ · k · Fz · μ_surface · charge_scale · thermique`, vers le côté où le pneu penche, ajoutée à la force latérale avant l’ellipse d’adhérence |
| `camberGripOptimumRadians` (rad, 0 à 0,15, défaut 0) et `camberGripLossPerRad2` (rad⁻², 0 à 400, défaut 0) | μ(γ) avec un optimum | `μ_y × clamp(1 + s·(2·γo·γ − γ²), 0,5 ; 1,5)` : 1 à γ = 0, maximum `1 + s·γo²` en γ = γo, symétrique autour de γo ; le grip longitudinal ne change pas |
| `camberLoadShiftPerRad` (rad⁻¹, 0 à 15, défaut 0) | charge sur les 3 bandes | `x = clamp(shift·γ, ±0,9)` : la bande intérieure reçoit ×(1+x) de l’échauffement et de l’usure, l’extérieure ×(1−x), le centre est inchangé (énergie conservée). Bande 0 = gauche du véhicule, 2 = droite ; l’intérieure d’une roue gauche est la bande 2 |

## Carcasse

La carcasse règle la **réponse transitoire** du pneu, sans changer son régime établi. Deux paramètres par essieu (`tires.frontModel`, `tires.rearModel`), tous deux à 0 par défaut (solveur inchangé au bit près) :

| Paramètre | Rôle | Formule |
|---|---|---|
| `longitudinalRelaxationLengthMeters` (m, 0 à 1, défaut 0 ; réel 0,05 à 0,3) | relaxation longitudinale | `κ_eff` suit le glissement `κ` par un filtre du 1er ordre en distance : pas `1 − e^(−V·dt/σx)`, `V = max(0,5 ; vitesse)`. Seule la force des brosses lit `κ_eff` ; le glissement publié et l’échauffement restent bruts. |
| `carcassLateralDampingRatio` (ζ, 0 ou 0,2 à 3, défaut 0) | carcasse latérale en ressort-amortisseur | remplace le filtre du 1er ordre : `e'' + 2ζω e' + ω²(e − α) = 0`, `ω = V/σy`, `σy` = longueur de relaxation latérale du profil de surface (charge, saturation inchangées). Intégration exacte sur le pas. Dépassement `exp(−πζ/√(1−ζ²))` sous ζ = 1, aucun écart statique. |

À l’arrêt, la carcasse n’écrit pas la déflexion statique : le mélange `staticBlend` reste seul maître de la force. Scénario : `TireCarcassScenarios`.

Hors périmètre (lots suivants) : effet du carrossage sur `Mz` et sur l’angle de glisse de crête, carrossage dynamique arrière (gain à la course). Scénario : `TireCamberScenarios` (voir le README de `RacingGame.Physics.Headless`).

## Déformation visuelle

Le pneu se déforme à l’écran (écrasement de la bande, gonflement du flanc, décalage latéral et longitudinal de l’empreinte, inclinaison sur vibreur ou carrossage). Cette déformation est **purement visuelle** : elle ne change aucun effort, aucun état ni `TireDeflectionMeters`. Le HUD en reprend la forme (voir plus haut) au lieu de lire `TireDeflectionMeters`.

**Contrat `TireDeformation`** ([`Contracts/TireDeformation.cs`](../src/RacingGame.Physics/Contracts/TireDeformation.cs)). Seul point de contact entre le modèle de pneus et le rendu, exprimé en grandeurs géométriques et non en grandeurs propres aux brosses. Un `TireDeformationSet` (AVG, AVD, ARG, ARD) traverse `VehicleRenderSnapshot.TireDeformations` (avec `HasTireDeformations`) puis `VehiclePresentation.TireDeformations`, interpolé par `VehiclePresentationInterpolator`. Un solveur qui ne publie rien (présentation `null`) donne des pneus au repos, sans erreur.

| Champ | Unité | Sens |
|---|---|---|
| `InContact` | — | Roue au sol ; sinon la cible visuelle est nulle. |
| `RadialDeflectionMeters` | m, ≥ 0 | Écrasement de la bande au centre de l’empreinte. |
| `LateralDeflectionMeters` | m, signé | Décalage de l’empreinte par rapport au plan de jante, le long de +Y. Positif quand le sol pousse le pneu vers la gauche. |
| `LongitudinalDeflectionMeters` | m, signé | Décalage de l’empreinte par rapport au moyeu, le long de +X. Positif en traction. |
| `GroundInclinationRad` | rad, signé | Inclinaison du sol autour de X, carrossage relatif au sol compris. Positive quand le sol monte vers +Y. |

Repère de roue (ISO 8855) : X vers l’avant de la roue, Y vers la gauche le long de l’axe, Z vers le haut dans le plan de la roue. Il suit le braquage et le carrossage mais pas la rotation de la roue, et garde les mêmes signes aux quatre roues (pas de miroir gauche/droite). Signes de référence : en virage à gauche, `Lateral > 0` sur les roues chargées ; au freinage, `Longitudinal < 0` ; vibreur à gauche de la roue, `GroundInclination > 0`.

**Estimation actuelle** ([`BrushTireDeformation`](../src/RacingGame.Physics/BrushTireDeformation.cs), seul code qui connaît les brosses). Le radial reprend la déflexion radiale publiée. Les décalages suivent la théorie de la corde tendue : `Δy = Fy / k_y` avec `k_y = Cα / σy` (raideur de dérive sur longueur de relaxation latérale, celle du pas courant), et `Δx = Fx / k_x` avec `k_x = Cκ / σx` (raideur de glissement longitudinal sur la demi-longueur d’empreinte, au moins 0,05 m). Sans longueur de relaxation, `σy` vaut 0,25 m. Chaque décalage est borné à ±0,05 m, l’inclinaison `−asin(n·Y)` à ±0,3 rad. Sans contact ou sans charge, le résultat est `default`. Ces raideurs ne servent qu’à la visualisation et ne rétroagissent jamais sur les efforts.

**Moteur visuel.** [`TireDeformationVisualizer`](../src/RacingGame.Physics/Presentation/TireDeformationVisualizer.cs) (sans Godot) mesure la géométrie du pneu sur son maillage (`TireVisualGeometry` : rayon extérieur R, rayon de jante Rb, demi-largeur), applique les gains, les bornes (`maxDeflectionFraction` de la hauteur de flanc, 0,2 rad d’inclinaison) et un lissage exponentiel d’affichage, puis fournit le déplacement de référence de chaque sommet. `TireDeformation.gdshader` en est le jumeau GLSL ; `VehicleTireDeformation` convertit les paramètres dans le repère local de chaque maillage et alimente les uniformes d’instance. Réglages dans `visual.tireDeformation` du manifeste ([référence](../src/RacingGame.Client/vehicles/README.md#référence-des-champs)).

Valeurs de la Porsche 911 GT3 R (992), mesurées par les scénarios headless (`TireDeformationScenarios`) : latéral AVD en virage à gauche à 25 m/s : +3,6 mm ; pic radial AVG sur un vibreur de 30 mm à 150 km/h : 15,4 mm contre 11,3 mm en statique ; raideur latérale effective `k_y` ≈ 618 kN/m. La déformation est donc discrète aux gains par défaut ; `lateralGain` permet de l’accentuer sans toucher à la physique.

**Brancher un autre modèle de pneus.** Écrire un producteur qui remplit un `TireDeformationSet` dans le snapshot (`VehicleRenderSnapshot.TireDeformations`, `HasTireDeformations` à vrai) à partir de son propre état, en respectant le repère et les signes ci-dessus. Rien ne change côté rendu : `TireDeformationVisualizer`, `VehicleTireDeformation` et le shader ne référencent que le contrat. Le contrôle de découplage vérifie par `rg` que ces trois fichiers ne citent ni `VehicleSimulator`, ni `BrushTireModel`, ni `BrushTireDeformation`, ni les types de télémétrie ou de surface, et que `BrushTireDeformation.cs` ne cite ni `Presentation` ni `Godot`.

**Limites assumées du rendu.** Le shader ne recalcule pas les normales : l’ombrage de la bande aplatie garde celles du pneu rond. Il ne reproduit que l’albédo, la rugosité, le métal, la normal map et `uv1` du `StandardMaterial3D` d’origine ; l’émission, la texture de métal et les couleurs de sommet sont ignorées, donc un pneu qui en dépend n’est pas adapté. Le composant est attaché après le `Reparent` de `BuildWheel` (`VehicleView`), quand les nœuds sont à leur place de repos.

**Essais en jeu restants** (non couverts par les scénarios) : vue extérieure à Imola en virage rapide (flanc extérieur avant écrasé et décalé, sans scintillement quand la roue tourne) ; vibreurs (écrasement bref, pneu qui ne traverse pas le vibreur) ; arrêt (légère assise, pas d’enfoncement de la bande dans la route, sinon comparer la hauteur du moyeu visuel à `R − δ`) ; ombres et rétroviseurs (pas d’artefact) ; gains (`lateralGain` 2 à 3 si l’effet est trop discret, puis retour à la valeur retenue).

## Plats

Un blocage ou un glissement prolongé use toujours la même portion de bande. Le plat qui en résulte revient au contact une fois par tour de roue et se ressent dans le volant et la caisse. Il a son propre état, `TireFlatSpotState` (64 cases par roue), parce que les 8 secteurs de `TireSpatialState` sont trop grossiers pour un plat, plus grand que l’empreinte (environ 33°).

**Formation.** Pendant chaque pas en contact, l’énergie de glissement `tireSlipHeating × dt` est déposée sous l’empreinte, sans la flexion de carcasse : seule la puissance de glissement use la bande. La profondeur ajoutée vaut `énergie (MJ) × flatSpotDepthMmPerMJ × surface de référence / surface d’empreinte`, le dernier facteur valant 1 pour la surface nominale. Le profil est borné à `flatSpotMaxDepthMm`. Seule la partie non uniforme est conservée : l’usure uniforme reste gérée par le modèle d’usure existant, et un tour complet de glissement ne crée aucun plat. Sans roulement hors contact, aucun dépôt ; `flatSpotDepthMmPerMJ` à 0 n’appelle même pas le dépôt.

**Contact.** Le déficit de rayon moyen sur l’empreinte (`MeanDeficitMeters`, nul sur un tour) est appliqué au pas. Quand le plat passe sous l’empreinte, la déflexion diminue : la charge normale, le rayon sous charge et les efforts du pneu varient une fois par tour. La masse non suspendue et l’amortissement du pneu filtrent naturellement ce choc. Une roue bloquée à l’arrêt sur son plat reste stable et la voiture reste posée.

**Ressenti.** Le plat passe par les chemins existants : la composante « route » du FFB (variation de charge au-dessus de 4 Hz, voir [force-feedback.md](force-feedback.md)) et les vibrations de l’habitacle (`SuspensionForceNewtons`). Aucune composante artificielle n’est ajoutée.

**Calibrage Porsche 992 GT3 R** (estimé, sans donnée constructeur) : 4,5 mm/MJ et 3 mm de plafond, identiques aux deux essieux. Mesures headless :

| Cas | Résultat |
|---|---|
| blocage franc de 0,5 s à 180 km/h | plat de 0,336 mm (cible 0,2 à 0,5 mm) |
| blocage de 1,5 s | plat de 1,147 mm (cible au moins 1 mm) |
| ABS au niveau par défaut, tour d’Imola de l’IA | plat maximal de 0,012 mm (seuil 0,05 mm) |
| coût à 4 000 Hz, freinages et accélérations alternés | environ 5 % du temps de pas (échec au-delà de 7 %) |

Le plat agit sur le contact, sur l’essieu avant comme sur l’arrière. Sur la Porsche, le plat n'a aucun gain du manifeste : le signal est physique (environ 0,002 N·m au volant par mm de plat à la fréquence de roue, environ 19 Hz à 150 km/h), amplifiable par le curseur « Charge et route ». Le détail est dans [force-feedback.md](force-feedback.md) et dans [SPECIFICATIONS de la Porsche](../src/RacingGame.Client/vehicles/2024_porsche_992_gt3_r/SPECIFICATIONS.md).

**Affichage.** `VehicleRenderSnapshot.TireFlatSpotDepthMm` (mm, AVG/AVD/ARG/ARD) est publié à chaque pas. Le HUD l’affiche sur la ligne d’usure au-delà de 0,1 mm (orange) ; le tableau de bord passe au rouge au-delà de 0,3 mm.

**Limites assumées.** Un plat profond ne réduit pas encore la surface de contact locale : seule l’usure moyenne agit sur l’adhérence. La chauffe locale du plat est négligée, et la phase de rotation visuelle n’est pas celle du solveur, donc le plat ne se voit pas à l’écran. Le changement de pneus au stand n’est pas encore modélisé. Scénarios : `TireFlatSpotScenarios` (voir le README de `RacingGame.Physics.Headless`).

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
