# Chantier « porsche-992-cup » — index

Orchestrateur : Haiku, thinking low

Objectif : Porsche 911 GT3 Cup (992) jouable, tirée du mod AC `ac_cars/bny_porsche_992_gt3_cup` (GLB, physique, son, habitacle), avec des outils AC réutilisables et un rayon de roue par essieu dans la physique.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 26-porsche-992-cup

## Règles communes

- Worktree `C:\Projets\RacingGame-porsche992`, branche `feature/porsche-992-mod` ; le mod `ac_cars/` n'est jamais commité ni modifié.
- Véhicule `porsche_992_gt3_cup` ; la GT3 R et l'AMG restent identiques au bit (empreintes sans `--update-fingerprints`, sauf ajout de l'entrée Cup).
- Outils Python : stdlib (+ Pillow déjà utilisé par `ac_visual.py`), lancés avec `-I`, chemins en argument ; sorties intermédiaires dans `artifacts/porsche-992-cup/`.
- Validation : règle de `AGENTS.md` ; exception : prompt 06 lance une fois `verify-quick.ps1 -ImportAssets` pour importer la GLB.

## Contrats figés

- [contrat-repere.md](contrat-repere.md) : repères AC, GLB, physique ; grandeurs dérivées chiffrées.
- [contrat-rayon.md](contrat-rayon.md) : rayon avant facultatif, sites par roue et frontière, cas de référence.
- [contrat-physique.md](contrat-physique.md) : correspondances `.ini`/`.lut` → manifeste, vraisemblance, aéro.
- [contrat-modele.md](contrat-modele.md) : outil kn5 → GLB, matériaux, nommage, contrôles géométriques.
- [contrat-inventaire.md](contrat-inventaire.md) : nœuds, animations, LED, textures, son du mod (rempli au prompt 01).

## Acquis

- Prompt 01 : inventaire du mod fait (`tools/assetto_corsa/ac_car_inventory.py`, `contrat-inventaire.md` rempli) ; `ac_cars/` ignoré par git.
- Prompt 01 : WIPER, SHIFT_UP et SHIFT_DW absents de l'arbre kn5 ; kn5 v6 se termine par le marqueur AC_CENTRALE_DECRYPT, toléré par `kn5.py`.
- Prompt 02 : `VehicleSpecs.FrontWheelRadiusMeters` et `WheelRadius(front)` alimentent contact, géométrie et pivot ; sans clé, empreintes inchangées.
- Prompt 02 : vitesse angulaire en roue libre = v/(R−δ) (δ = `TireDeflectionMeters`, ≈ 11 mm avant, 14 mm arrière à 30 m/s) ; un cas en v/R brut est faux de 3,6 à 4,3 %.
- Prompt 03 : `SessionInfo.Vehicle.Dynamics.FrontWheelRadiusMeters` et `Visual.ImportedFrontWheelRadiusMeters` (= arrière sans clé) ; client : échelle, repos et émissions par essieu.
- Prompt 04 : `ac_car_data.py` lit le mod et écrit `physics-fragment.json` ; valeurs réelles via `--overrides` (`overrides/porsche_992_gt3_cup.json`). Ressorts et amortisseurs bruts du mod hors plage : repli sur GT3 R × masse suspendue.
- Prompt 04 : `cdaBody` regroupe BODY et FIN (CL_GAIN = 0), `cdaWings` les autres : choix à confirmer au prompt 06.
- Prompt 03 : une propriété publique ajoutée à `VehicleVisualConfiguration` change l'empreinte json de la GT3 R ; la clé est `internal` + `[JsonInclude]`, lue par une méthode publique.

## Prompts

- [Prompt 01 — Inventaire du mod](prompt-01.md) — Fait — vague 1, parallélisable avec 02
- [Prompt 02 — Rayon de roue par essieu : physique](prompt-02.md) — Fait — vague 1
- [Prompt 03 — Rayon de roue par essieu : frontière et client](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Convertisseur des données physiques AC](prompt-04.md) — Fait — dépend de 01 — vague 2, parallélisable avec 03 et 05
- [Prompt 05 — Import kn5 → GLB](prompt-05.md) — À faire — dépend de 01 — vague 2
- [Prompt 06 — Package du véhicule](prompt-06.md) — À faire — dépend de 03, 04, 05
- [Prompt 07 — Son](prompt-07.md) — À faire — dépend de 06
- [Prompt 08 — Habitacle : écran, LED, essuie-glace, rétroviseurs](prompt-08.md) — À faire — dépend de 06 — essai en jeu
- [Prompt 09 — Pneus et calage au temps au tour](prompt-09.md) — À faire — dépend de 06 — essai en jeu
- [Prompt 10 — Revue](prompt-10.md) — À faire — dépend de 07, 08, 09
- [Prompt 11 — Finalisation](prompt-11.md) — À faire — dépend de 10
