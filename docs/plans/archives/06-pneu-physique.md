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

## Prompt 03 — S3 : carrossage — Fait

Poussée de carrossage, μ(γ) avec un optimum, répartition de la charge sur les 3 bandes thermiques (`TireSpatialState`). Aujourd'hui le carrossage n'est que géométrique (`VehicleSimulator.Steering.cs`).

Contrat (tous les paramètres sont dans `tires.frontModel` / `tires.rearModel` = `TireModelSettings`, par essieu ; **0 par défaut = résultat identique au bit près**, chaque effet est court-circuité à 0 ; la Porsche n'est pas modifiée) :

- Carrossage d'un pneu : inclinaison **vers l'intérieur** γ (rad, positive = haut du pneu vers l'axe de la voiture) mesurée **par rapport au sol** : `γ = asin(côté · axe_roue · normale_sol)` (côté = +1 à gauche, −1 à droite), donc géométrie de suspension (`steering.front.camberRadians` et gain), roulis de caisse et dévers sont inclus. Pour une roue sans carrossage de direction (arrière, ou avant sans bloc `steering`), `staticCamberRadians` (rad, convention de `steering.camberRadians` : positive = haut vers l’extérieur ; −0,2 à 0,2 ; défaut 0) s’ajoute.
- `camberThrustPerRad` (rad⁻¹, 0 à 6, défaut 0 ; ordre de grandeur réel 2 à 3) : poussée latérale `F = −côté · γ · k · Fz · μ_surface · charge_scale · thermique`, vers le côté où le pneu penche, ajoutée à la force latérale du pneu **avant** l’ellipse d’adhérence (elle consomme donc du grip).
- `camberGripOptimumRadians` (rad, 0 à 0,15, défaut 0) et `camberGripLossPerRad2` (rad⁻², 0 à 400, défaut 0) : `μ_y × clamp(1 + s·(2·γo·γ − γ²), 0,5 ; 1,5)`, soit 1 à γ = 0, maximum `1 + s·γo²` à γ = γo, parabole décroissante au-delà (grip latéral seul ; le longitudinal est inchangé).
- `camberLoadShiftPerRad` (rad⁻¹, 0 à 15, défaut 0) : part de la charge déplacée de la bande extérieure vers l’intérieure (`x = clamp(shift·γ, ±0,9)`, intérieure ×(1+x), extérieure ×(1−x), centre inchangé : énergie conservée) pour l’échauffement et l’usure des 3 bandes de `TireSpatialState` (bande 0 = gauche du véhicule, 2 = droite ; l’intérieure d’une roue gauche est la bande 2).
- Hors périmètre (reste S4/S5) : effet du carrossage sur Mz, sur l’angle de glisse de crête, carrossage dynamique arrière (gain à la course).
- Scénario `TireCamberScenarios` : formules et validation (bornes, 0 = neutre au bit près), poussée de carrossage (signe, linéarité, symétrie gauche/droite, ordre de grandeur de la formule), optimum de μ(γ) (grip maximal à γo, plus bas des deux côtés, Porsche en virage établi : utilisation arrière minimale à γo), répartition sur 3 bandes (bande intérieure plus chaude, énergie conservée, sans effet à 0), cohérence 400/4 000 Hz en virage établi, zéro allocation du pas.

## Prompt 04 — S4 : carcasse — Fait

Relaxation longitudinale ; carcasse latérale en ressort et amortisseur au lieu du filtre du 1er ordre ; cohérence avec l'empreinte statique.

Contrat (paramètres dans `tires.frontModel` / `tires.rearModel` = `TireModelSettings`, par essieu ; **0 par défaut = résultat identique au bit près**, chaque effet est court-circuité à 0 ; la Porsche n'est pas modifiée) :

- `longitudinalRelaxationLengthMeters` (m, 0 à 1, défaut 0 ; ordre de grandeur réel 0,05 à 0,3) : retard du glissement longitudinal vu par la bande, `κ_eff ← κ_eff + (κ − κ_eff)(1 − e^(−V·dt/σx))` avec `V = max(0,5 ; vitesse de déplacement)` (la même distance de relaxation quelle que soit la vitesse). Seule la force des brosses (et le creusement) lit `κ_eff` ; le glissement publié (ABS, antipatinage, télémétrie) et l'échauffement gardent le glissement brut.
- `carcassLateralDampingRatio` (ζ, 0 ou 0,2 à 3, défaut 0 = filtre du 1er ordre actuel) : l'angle de glisse effectif suit l'angle de glisse comme un ressort-amortisseur en coordonnées de roulement, `e'' + 2ζω e' + ω²(e − α) = 0` avec `ω = V/σy` ; `σy` est la longueur de relaxation latérale du profil de surface (inchangée : charge, saturation), moyenne pondérée sur l'empreinte. Intégration exacte sur le pas (cible constante), donc réponse indépendante du pas, y compris à ω·dt > 1. Régime établi = cible : aucun écart statique ; dépassement `exp(−πζ/√(1−ζ²))` sous ζ = 1.
- Cohérence avec l'empreinte statique : l'état de carcasse (angle et vitesse) n'écrit jamais `_staticDeflections` ; à l'arrêt (`V` plancher 0,5 m/s) le mélange statique existant (`staticBlend`) reste seul maître de la force, la carcasse converge vers la cible sans dérive. Perte de contact : état remis à 0.
- Hors périmètre : masse de carcasse indépendante (ω fixé par σy), carcasse longitudinale en ressort-amortisseur, activation sur la Porsche (S5 décide).
- Scénario `TireCarcassScenarios` (`TireCarcass`, helper pur) : bornes et neutralité (0 au bit près), échelon de glissement (63 % après une longueur, indépendant de la vitesse et du pas), échelon d'angle (dépassement et distance du pic théoriques, ζ = 1 et 2 sans dépassement, stabilité à ω·dt élevé et à l'arrêt), véhicule en virage établi (Porsche, deux essieux actifs : déterministe à 0, utilisation inchangée à 5 %, cohérence 400/4 000 Hz à 5 %, zéro allocation).

## Prompt 05 — S5 : FFB en physique pure — Abandonné

Scénario A/B Mz(α) et contre-braquage spontané, puis indices synthétiques `frontSaturation` et `rearSlip` à 0 par défaut une fois S3 et S4 validés. Réactiver `peakSlipAngleLoadExponent` (cible 0,3) en revoyant la chasse (croissance avec la charge, forme de décroissance) pour garder l’allègement avant la limite ; stabiliser au préalable l’écart 400/4 000 Hz de la saturation avant. Essais sur la Moza R12.

Contrat livré (paramètres de `physics.steering.cues`, **0 par défaut = résultat identique au bit près** ; la Porsche n’est pas modifiée) :

- `frontSaturationPhysicalShare` et `rearSlipPhysicalShare` (0 à 1, défaut 0) : part retirée de `FrontSaturationNm` / `RearSlipNm` ; à 1 seul le couple d’alignement physique agit. Les indices `FrontSaturation01` / `RearSlipActivation01` (amortissement libéré) ne changent pas.
- Scénarios [`FfbPhysicalScenarios`](../../src/RacingGame.Physics.Headless/FfbPhysicalScenarios.cs) : neutralité des parts, A/B de Mz(α) (pic à 3,7° contre 7,0° pour l’effort ; mélangé à 98 % du pic d’effort : A 38 %, B 88 %), contre-braquage spontané (19,5 N·m physiques 300 ms après +1°).
- **Reste à faire** : `peakSlipAngleLoadExponent` reste à 0 sur la Porsche. À 0,3, trois scénarios FFB échouent (virage lent sec, anticipation du sous-virage sec, cohérence 400/4 000 Hz : 27,1/32,4 N·m) ; variantes de chasse (`decayExponent` 1,5 / 1,0 / 0,7, `loadExponent` 0 / 0,2) sans effet utile ; chiffres dans [tire-model](../tire-model.md). Cause identifiée : la roue intérieure atteint 98,5 % d’utilisation avant l’extérieure. L’écart 400/4 000 Hz de la saturation avant (97 % de sa tolérance à 0) vient de la trajectoire en boucle ouverte (dérive avant +9 % à 2 s après le passage à 100 % des gaz), à traiter côté groupe motopropulseur ou par une manœuvre moins sensible. Piste : arrêter les scénarios à la saturation de l’axe (les deux roues) plutôt qu’à la première roue.
- **Suite reprise par le plan [07-ffb-physique-pure](07-ffb-physique-pure.md)** (Prompts 04 et 08), qui retire toutes les composantes synthétiques.
- Essais à faire sur la Moza R12 V2 : sous-virage et rappel du décrochage avec les parts à 0, 0,5 et 1 (saturation avant, contre-braquage spontané) ; ressenti du couple d’alignement seul à la limite avant.
