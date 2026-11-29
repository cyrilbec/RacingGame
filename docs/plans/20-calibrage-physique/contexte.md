# Chantier « calibrage-physique » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Demande et fiche de cadrage (2026-11-29)

Demande : « que les voitures réagissent de manière réaliste sur le sec, la pluie, etc. ; définir un protocole de calibrage de la physique, des voitures et des pneus ».

- **Symptôme** : la pluie est peu crédible ; plus généralement, aucune méthode ne confronte les voitures à des références réelles sourcées et vérifiées automatiquement.
- **Références acceptées** : données publiques réelles (chronos, BoP, ordres de grandeur publiés) et littérature de dynamique du véhicule. Pas de télémétrie de simulateur comme référence (la télémétrie MoTeC existante vient d'ACC).
- **Priorité** : fidélité physique, quitte à changer le modèle si le calage ne suffit pas.
- **Périmètre** : Porsche 992 GT3 R et Mercedes-AMG GT3 ; sec et plusieurs hauteurs d'eau (humide à détrempé).
- **Hors périmètre** : retour de force (aucun réglage FFB ; ses scénarios restent juges), surfaces hors piste, nouveau composé intermédiaire, carte d'eau et trajectoire sèche (déjà portées par `TrackWaterState`), modification du modèle de pneu ou d'eau (option C, ci-dessous).
- **Réussi si** : le scénario `calibrage réel` passe pour les deux voitures (toutes les bandes de `contrat-references.md`) **et** l'essai en jeu (Moza R12, Imola, sec puis 0,5 / 1 / 2,5 mm) donne une perte d'adhérence progressive avec l'eau, de l'aquaplanage en eau stagnante à haute vitesse et des glissades rattrapables.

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

## Sources

- ISO 4138:2021, essai en virage stabilisé (gradient de sous-virage) ; ISO 7401:2011, réponse transitoire (échelon de braquage).
- W. F. Milliken, D. L. Milliken, *Race Car Vehicle Dynamics*, SAE, 1995, chap. 5 et 6 (gradient de sous-virage, réponse en lacet).
- H. B. Pacejka, *Tire and Vehicle Dynamics*, 3e éd., 2012 (longueur de relaxation, pics de dérive).
- D. F. Moore, *The Friction of Pneumatic Tyres*, 1975 (trois zones du contact mouillé) ; B. N. J. Persson et al., « Rubber friction on wet and dry road surfaces », *J. Phys.: Condens. Matter* 17, 2005.
- W. B. Horne, R. C. Dreher, *Phenomena of pneumatic tire hydroplaning*, NASA TN D-2056, 1963.
- Chronos : pole LMGT3 WEC Imola 2024 1:42,365 ; GTWC Imola 2022 1:39,5–1:41 (cités dans `docs/vehicle-calibration.md`).

## Décisions

- 2026-11-29 : option B retenue par l'utilisateur, avec point de décision vers C au prompt 09.
