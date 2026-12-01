# Chantier « calibrage-physique » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Demande et fiche de cadrage (2026-11-29)

Demande : « que les voitures réagissent de manière réaliste sur le sec, la pluie, etc. ; définir un protocole de calibrage de la physique, des voitures et des pneus ».

- **Symptôme** : la pluie est peu crédible ; plus généralement, aucune méthode ne confronte les voitures à des références réelles sourcées et vérifiées automatiquement.
- **Références acceptées** : données publiques réelles (chronos, BoP, ordres de grandeur publiés) et littérature de dynamique du véhicule. Pas de télémétrie de simulateur comme référence (la télémétrie MoTeC existante vient d'ACC).
- **Priorité** : fidélité physique, quitte à changer le modèle si le calage ne suffit pas.
- **Périmètre** : Porsche 992 GT3 R, Mercedes-AMG GT3 et, depuis le 2026-12-01, Porsche 992 GT3 Cup ; sec et plusieurs hauteurs d'eau (humide à détrempé).
- **Hors périmètre** : retour de force (aucun réglage FFB ; ses scénarios restent juges), surfaces hors piste, nouveau composé intermédiaire, carte d'eau et trajectoire sèche (déjà portées par `TrackWaterState`), modification du modèle de pneu ou d'eau (option C, ci-dessous).
- **Réussi si** : le scénario `calibrage réel` passe pour les trois voitures (toutes les bandes de `contrat-references.md`, hors estimations rendues informatives au prompt 09) **et** l'essai en jeu (Moza R12, Imola, sec puis 0,5 / 1 / 2,5 mm) donne une perte d'adhérence progressive avec l'eau, de l'aquaplanage en eau stagnante à haute vitesse et des glissades rattrapables.

## Faits établis (2026-11-29)

- Procédure existante : `docs/vehicle-calibration.md` (sous-système par sous-système, banc `--calibrate`, QSS `--lap`, cibles du pneu pluie relatives au slick). Appliquée à la Porsche à Imola ; la Mercedes a des bandes de performance (`CalibrationScenarios.VerifyPerformance`, `Program.cs` ~l.362).
- Pneu : modèle à brosses combiné (`BrushTireModel.cs`), μ par surface et par composé (`tires.compounds.list[].surfaces.tarmacWet`, slick ≈ 0,38 / 0,31), température, pression, usure (`TireModelSettings`, `TireSpatialState`).
- Eau : `TrackWaterState.Wetness = 1 − exp(−h / 0,15 mm)` (`TrackWaterSettings.WetnessReferenceMeters`) : 96 % dès 0,5 mm ; au-delà, seule la portance d'aquaplanage (`Aquaplaning.cs`, Horne v = 1,76·√p_kPa, évacuation des sculptures) dépend de la hauteur. Les hauteurs 0,5 et 2,5 mm risquent donc de ne différer qu'à haute vitesse.
- `TrackWaterState.Fill(depth)` impose une hauteur uniforme, au-delà de la bande comprise : banc mouillé possible sur route plate (`WetGripScenarios`, réglages `Frozen`).
- Aucun essai transitoire (ISO 7401) ni gradient de sous-virage (ISO 4138). `TireTargetSheetScenarios` ne fait qu'afficher. Les bancs existants tournent à 400 Hz ; la cadence par défaut du solveur est 1000 Hz (`SimulationRate.DefaultFrequencyHz`).
- `WetAiScenarios` exige un slick 40 à 90 % plus lent sous I 50 : plausible pour un slick, rien ne contrôle le pneu pluie contre un écart réel.

## Options

| Option | Contenu | Décision |
|---|---|---|
| A. Calage seul | fiche de références, contrôles des grandeurs déjà mesurées, retouche des manifestes | écartée : ne mesure ni les transitoires ni l'effet de la hauteur d'eau et de la vitesse |
| **B. Protocole complet** | A + banc ISO 4138 / 7401 + banc mouillé hauteur × vitesse + QSS à hauteur uniforme, calage des deux voitures, procédure documentée | **retenue**, avec point de décision vers C |
| C. Référence du domaine | B + μ mouillé fonction de la hauteur et de la vitesse de glissement (zones de Moore, Persson 2005) derrière un bloc de manifeste | différée : n'est justifiée que si la mesure du prompt 09 montre que le calage ne suffit pas |

Inconnue décisive : le modèle actuel, calé, tient-il les bandes à toutes les hauteurs et vitesses ? Le prompt 09 tranche. S'il est `Bloqué (décision : option C)`, reprendre `/write-plan` en mise à jour du plan 20 avec son tableau.

## Pré-mortem (plan fini, résultat décevant : pourquoi ?)

- Références inventées ou trop étroites → prompt 01 : chaque bande porte sa source ou la mention « estimation » ; une bande ne se resserre qu'avec une source.
- Mesure du banc biaisée (cadence, pneus qui chauffent, bruit de ±0,1 g relevé sur `Circle`) → bancs à 1000 Hz, pneus à température de fenêtre, contrôle de répétabilité dans le scénario du banc.
- Surcalage : deux voitures, deux jeux de multiplicateurs mouillés sans raison → règle de `contrat-calage.md` (même classe de pneu, mêmes multiplicateurs sauf source).
- Calage qui casse les scénarios existants (pneus pluie, IA mouillée, plafond FFB d'Imola) → scénarios intouchables, sauf seuil estimé contredit par une bande sourcée, à justifier dans un commit séparé.
- Chiffres justes, ressenti faux → essais en jeu aux prompts 06, 08 et en finalisation, grille d'essais.
- Banc trop long pour la suite headless → QSS sorti des assertions si la durée totale dépasse 120 s (prompt 05).

## Mise à jour du 2026-12-01 : Porsche Cup et corrections du plan

Demande : « que peut-on améliorer dans le plan 20 ? il faut désormais ajouter la Porsche Cup ». Aucun prompt n'était fait.

Faits établis :

- La Cup (`porsche_992_gt3_cup`, plan 26) n'a ni ABS ni antipatinage (`specs.Abs is null`, contrôle `CockpitScenarios.CupWithoutAids`). Son pneu est celui de la GT3 R à l'échelle s = 0,862, calée sur le rapport de chronos QSS à Imola (1,0345, cible 1,035 : Carrera Cup Deutschland 2024 contre GTWC) ; son `aeroMap` est celle de la GT3 R à l'échelle (appui × 0,83). Aucun scénario de performance ne la couvre.
- `CalibrationScenarios.Braking` (~l.192) compte déjà le temps de blocage (glissement < −0,5) ; `BestBraking` cherche la meilleure pédale par pas de 0,05.
- `TrackWaterSettings.WetnessReferenceMeters` est une valeur par défaut du code, lue aussi par `WetGripField` (IA), `GameHost.Tick` et le shader `RubberOverlay` : ce n'est pas une donnée de manifeste.
- Calcul sur les bandes d'origine : avec `Wetness` saturée dès 0,5 mm, un pneu pluie à ratio constant 0,60 de H2 à H4 passe W4, W6 et W7 à la fois (elles se recouvrent). Les bandes ne contrôlaient donc pas la « perte progressive avec l'eau » de la fiche de cadrage.
- Horne : v = 1,76·√p_kPa donne environ 85 km/h vers 180 kPa ; l'aquaplanage peut donc déjà jouer à 80 km/h sur 2,5 mm selon `evacuationMm`. Seule la mesure du prompt 04 le dira.
- D5 (200-0) et P2 (vitesse de pointe) n'avaient aucune mesure définie dans `contrat-banc.md`.
- Le skill `/launch-plan` ne connaît pas la mention « essai en jeu » : l'orchestrateur enchaîne les prompts de calage.

Décisions de l'utilisateur (2026-12-01) :

- Cup : périmètre complet (sec, transitoires, mouillé), bandes de classe `cup`, prompt 13 de calage sec après la GT3 R (C1 = rapport de chronos à la GT3 R calée).
- Freinage de la Cup mesuré au seuil (dichotomie sur une pédale constante sans blocage) ; les voitures à ABS gardent la pédale à fond. Écartés : roues bloquées (mesure le glissement, pas le pic), pas de bande de frein (freinage mouillé non calé).
- Décision vers l'option C seulement sur une bande `Blocking` (sourcée, ou W16 qui porte le critère de la fiche) ; une estimation non tenue devient informative (`CalibrationTargets.Informative`) et est rendue à l'utilisateur avec la grille d'essais.
- Faisabilité mouillée au prompt 04 (balayage de `WetnessReferenceMeters` par `--wetness-ref-mm`, sans toucher au code), verdict dans les Acquis ; `WetnessReferenceMeters` reclassée « constante de code », commit séparé.
- `--group dry|wet|qss` et un scénario par groupe ; budget de 300 s pour les trois voitures.
- Non retenu : arrêt du plan aux essais en jeu (l'orchestrateur continue ; les essais se font sur la branche à la fin).

Corrections sans décision : mesure de chaque bande tabulée dans `contrat-banc.md` (D5, P2, C2 comprises) ; prompts de calage `Fait` avec bande bloquante documentée, le prompt 09 tranche seul ; ligne de `PerformanceBands` (`Program.cs` ~l.391).

Pré-mortem, ajouts :

- Seuil de freinage de la Cup bruité (dichotomie à 1/64 de pédale, blocage bref toléré) → contrôle de répétabilité au bit et pédale dans ]0,2 ; 1[ dans `banc réel`.
- Calage de la GT3 R qui déplace le rapport Cup / GT3 R → Cup après la GT3 R, C1 relatif, mesuré dans la même exécution.
- Changement de `WetnessReferenceMeters` qui casse l'IA mouillée ou le rendu de piste → commit séparé, scénarios `mouill` et `IA` dans l'itération du prompt 08, point de revue au prompt 11, aspect de la piste mouillée à regarder en jeu.
- Bandes Cup toutes estimées (seule C1 est sourcée) → priorité de recherche au prompt 01 ; une estimation Cup non tenue ne bloque pas.

## Sources

- ISO 4138:2021, essai en virage stabilisé (gradient de sous-virage) ; ISO 7401:2011, réponse transitoire (échelon de braquage).
- W. F. Milliken, D. L. Milliken, *Race Car Vehicle Dynamics*, SAE, 1995, chap. 5 et 6 (gradient de sous-virage, réponse en lacet).
- H. B. Pacejka, *Tire and Vehicle Dynamics*, 3e éd., 2012 (longueur de relaxation, pics de dérive).
- D. F. Moore, *The Friction of Pneumatic Tyres*, 1975 (trois zones du contact mouillé) ; B. N. J. Persson et al., « Rubber friction on wet and dry road surfaces », *J. Phys.: Condens. Matter* 17, 2005.
- W. B. Horne, R. C. Dreher, *Phenomena of pneumatic tire hydroplaning*, NASA TN D-2056, 1963.
- Chronos : pole LMGT3 WEC Imola 2024 1:42,365 ; GTWC Imola 2022 1:39,5–1:41 (cités dans `docs/vehicle-calibration.md`).

## Décisions

- 2026-11-29 : option B retenue par l'utilisateur, avec point de décision vers C au prompt 09.
- 2026-12-01 : Porsche Cup ajoutée et plan corrigé (section « Mise à jour du 2026-12-01 »).
