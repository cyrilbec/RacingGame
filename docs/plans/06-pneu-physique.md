# Chantier « pneu physique » — suite du pneu compact

Suite de [01-pneu-compact](archive/01-pneu-compact.md) (bilan et chiffres dans sa section « Bilan »). Lots à confier à Sonnet. Plan à détailler (contrats, règles communes, validation) avant le premier lancement.

## Faits établis (2026-11-27)

- `peakSlipAngleLoadExponent` existe (0 à 1, 0 par défaut) ; la Porsche est à 0. À 0,3, trois scénarios FFB échouent : l’allègement du volant avant la limite disparaît (pneu avant extérieur saturé plus tard).
- La cohérence 400/4 000 Hz de la composante de saturation avant est déjà à 97 % de sa tolérance à exposant 0.
- `tools/tire_sheet.py` décrit un seul composé avec une seule charge nominale (3 100 N, avant).

## Prompt 01 — S1 : séparer composé et surface — Fait

Bloc `tires.compound` (par essieu) portant μ, α\*, κ\*, traînée et glisse ; surfaces réduites à des multiplicateurs et à des comportements propres (gravier, eau). Migration de la Porsche à résultat identique (scénario d'égalité). Prérequis de l'AMG GT3 ; la fiche de `tools/tire_sheets/` devient la source du composé, une par essieu (charge nominale propre).

## Prompt 02 — S2 : fiche cible comportementale — Fait

g latéral à 80, 150 et 220 km/h (en régime établi), freinage de 250 à 80 km/h, fourchette de temps au tour à Imola. Sources publiques : tables BoP, feuilles de temps, vitesses des caméras embarquées croisées avec le rayon des virages des circuits importés. Scénario en mode rapport, puis tolérances.

Contrat livré ([`TireTargetSheetScenarios`](../../src/RacingGame.Physics.Headless/TireTargetSheetScenarios.cs), lancé avec `--stage imola_2024`, ~35 s ; `RACINGGAME_TIRE_TARGET_REPORT=1` = mode rapport sans assertion). Les cibles sont des **estimations** GT3 sur slicks, sans mesure ni donnée constructeur ; la physique n'est pas calée dessus. Le scénario affiche l'écart aux cibles et n'asserte que des **gardes** autour des mesures actuelles de la Porsche 992 (non-régression des lots S3 à S5), plus la croissance du g latéral avec la vitesse. Une garde ne bouge que volontairement, avec la fiche.

| Mesure | Cible estimée (source) | Mesuré (Porsche 992) | Garde |
|---|---|---|---|
| g latéral établi à 80 / 150 / 220 km/h (rayon réduit de 8 % jusqu'à ne plus tenir) | 1,6-2,2 / 2,0-2,7 / 2,4-3,3 (ordres de grandeur publics des GT3 : 1,6-2 g en lent, 2,5-3 g et plus en rapide avec appui ; données embarquées et analyses de télémétrie) | 1,50 / 1,64 / 1,78 | 1,35-1,65 / 1,50-1,80 / 1,63-1,93 |
| freinage ABS plein de 250 à 80 km/h | 85-135 m, 2,0-3,2 s (décélération moyenne 2-2,7 g, vitesses de caméras embarquées) | 118 m, 2,61 s (1,84 g) | 105-131 m, 2,35-2,9 s |
| tour optimal d'Imola (4,909 km, sec) | 95-112 s (temps de qualification GT3 publiés sur Imola, BoP et feuilles de temps, autour de 1 min 40) | 133,1 s (quasi-statique 121,3 s) | quasi-statique 117-126 s |

Constat : le grip latéral croît trop peu avec la vitesse (appui) et le tour est ~20 s au-dessus de la fourchette ; le freinage est dans la bande. Ces écarts sont à traiter par les lots suivants ou par un calage dédié, pas dans S2. Les sources restent à préciser (liens de feuilles de temps, rayons des virages d'Imola importés) avant de resserrer les cibles.

## Prompt 03 — S3 : carrossage — À faire

Poussée de carrossage, μ(γ) avec un optimum, répartition de la charge sur les 3 bandes thermiques (`TireSpatialState`). Aujourd'hui le carrossage n'est que géométrique (`VehicleSimulator.Steering.cs`).

## Prompt 04 — S4 : carcasse — À faire

Relaxation longitudinale ; carcasse latérale en ressort et amortisseur au lieu du filtre du 1er ordre ; cohérence avec l'empreinte statique.

## Prompt 05 — S5 : FFB en physique pure — À faire

Scénario A/B Mz(α) et contre-braquage spontané, puis indices synthétiques `frontSaturation` et `rearSlip` à 0 par défaut une fois S3 et S4 validés. Réactiver `peakSlipAngleLoadExponent` (cible 0,3) en revoyant la chasse (croissance avec la charge, forme de décroissance) pour garder l’allègement avant la limite ; stabiliser au préalable l’écart 400/4 000 Hz de la saturation avant. Essais sur la Moza R12.
