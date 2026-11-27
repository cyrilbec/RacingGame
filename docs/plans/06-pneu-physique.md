# Chantier « pneu physique » — suite du pneu compact

Suite de [01-pneu-compact](archive/01-pneu-compact.md) (bilan et chiffres dans sa section « Bilan »). Lots à confier à Sonnet. Plan à détailler (contrats, règles communes, validation) avant le premier lancement.

## Faits établis (2026-11-27)

- `peakSlipAngleLoadExponent` existe (0 à 1, 0 par défaut) ; la Porsche est à 0. À 0,3, trois scénarios FFB échouent : l’allègement du volant avant la limite disparaît (pneu avant extérieur saturé plus tard).
- La cohérence 400/4 000 Hz de la composante de saturation avant est déjà à 97 % de sa tolérance à exposant 0.
- `tools/tire_sheet.py` décrit un seul composé avec une seule charge nominale (3 100 N, avant).

## Prompt 01 — S1 : séparer composé et surface — À faire

Bloc `tires.compound` (par essieu) portant μ, α\*, κ\*, traînée et glisse ; surfaces réduites à des multiplicateurs et à des comportements propres (gravier, eau). Migration de la Porsche à résultat identique (scénario d'égalité). Prérequis de l'AMG GT3 ; la fiche de `tools/tire_sheets/` devient la source du composé, une par essieu (charge nominale propre).

## Prompt 02 — S2 : fiche cible comportementale — À faire

g latéral à 80, 150 et 220 km/h (en régime établi), freinage de 250 à 80 km/h, fourchette de temps au tour à Imola. Sources publiques : tables BoP, feuilles de temps, vitesses des caméras embarquées croisées avec le rayon des virages des circuits importés. Scénario en mode rapport, puis tolérances.

## Prompt 03 — S3 : carrossage — À faire

Poussée de carrossage, μ(γ) avec un optimum, répartition de la charge sur les 3 bandes thermiques (`TireSpatialState`). Aujourd'hui le carrossage n'est que géométrique (`VehicleSimulator.Steering.cs`).

## Prompt 04 — S4 : carcasse — À faire

Relaxation longitudinale ; carcasse latérale en ressort et amortisseur au lieu du filtre du 1er ordre ; cohérence avec l'empreinte statique.

## Prompt 05 — S5 : FFB en physique pure — À faire

Scénario A/B Mz(α) et contre-braquage spontané, puis indices synthétiques `frontSaturation` et `rearSlip` à 0 par défaut une fois S3 et S4 validés. Réactiver `peakSlipAngleLoadExponent` (cible 0,3) en revoyant la chasse (croissance avec la charge, forme de décroissance) pour garder l’allègement avant la limite ; stabiliser au préalable l’écart 400/4 000 Hz de la saturation avant. Essais sur la Moza R12.
