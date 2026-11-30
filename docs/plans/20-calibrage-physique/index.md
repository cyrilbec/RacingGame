# Chantier « calibrage-physique » — index

Orchestrateur : Haiku, thinking low

Objectif : protocole de calibrage reproductible confrontant la Porsche 992 GT3 R, la Mercedes-AMG GT3 et la Porsche 992 GT3 Cup (sans ABS) à des bandes réelles sourcées (sec, transitoires ISO, mouillé de 0,1 à 2,5 mm), puis calage des trois voitures par leurs données ; point de décision sur le modèle d'eau au prompt 09.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 20-calibrage-physique

## Règles communes

- Calage par les données (manifestes) et une seule constante de code, `TrackWaterSettings.WetnessReferenceMeters` ; aucun code de modèle ni effet synthétique. Mesure avant et après chaque levier.
- Bancs à 1000 Hz, fichiers neufs ; `CalibrationScenarios.cs` ne grossit pas. `<véhicule>` = nom du dossier.
- Prompt 09 `Bloqué (décision : option C)` : arrêt du plan, pas d'escalade ; reprendre `/write-plan` en mise à jour. Seule une bande sourcée ou W16 le déclenche.
- Validation : exception au règlement de `AGENTS.md` ; du prompt 05 au prompt 08, seuls les échecs `calibrage réel` des bandes encore à caler sont admis en fin de prompt.

## Contrats figés

- [contrat-references.md](contrat-references.md) : bandes D (classes GT3 et Cup), P, M, C, W, format de `CalibrationTargets`.
- [contrat-banc.md](contrat-banc.md) : manœuvres, formules, freinage au seuil, signatures de `HandlingBench`, `WetCalibrationBench`, `CalibrationQss`, sorties.
- [contrat-calage.md](contrat-calage.md) : leviers par bande, règles, scénarios intouchables.

## Acquis

- Prompt 01 : `CalibrationTargets.cs` (`Band`, `ClassOf`, `For`, `Informative` vide) et `docs/calibration-references.md` créés ; 31 identifiants (11 Blocking : D6, D8, D10, P1, C1, W8-W11, W15, W16) ; aucune bande modifiée (recherche web non menée, aucune source ajoutée).
- Prompt 02 : `HandlingBench` (K, StepSteer) et `CalibrationBenchSetup` créés, option `--calibrate-real` ; K sec R 40 m : Porsche GT3 R 0,194 °/g, Mercedes 0,254, Cup 0,217 ; a_y max R 40 m : 1,72 / 1,85 / 1,58 g ; `compound` sans effet dans la signature (composé porté par les specs).
- Prompt 03 : `WetCalibrationBench`, `CalibrationQss` et groupes `dry`/`wet`/`qss` créés. QSS sec slick : GT3 R 100,99 s, Mercedes 97,29 s, Cup 104,47 s. QSS GT3 R mouillé : +25,2 % (H3), +50,2 % (H4). QSS mouillé de la Cup dégénéré (~230,7 s en H3 et H4) : à traiter au prompt 04. Saturation : pluie entre H2 et H4 ne varie que de 2,5 à 3,3 % (W16 = 0,967 à 0,975, hors bande 0,70–0,92) ; slick à 80 km/h entre H2 et H4 : −12 à −21 %.
- Prompt 04 : mesures de départ dans `mesures-depart.md`. Faisabilité W16 oui (x = 0,5 retenu ; W16 = 0,975 à 0,15 mm, 0,824 à 0,5, 0,792 à 1, 0,829 à 2). Hors bande bloquantes : GT3 R D6, D8, W8, W9, W10, W16 ; Mercedes D6, D8, W8, W9, W10, W16 ; Cup D6, W8, W9, W10 (NaN), W11 (NaN), W16. QSS mouillé Cup confirmé dégénéré (~231 s).

## Prompts

- [Prompt 01 — Fiche de références sourcées](prompt-01.md) — Fait
- [Prompt 02 — Banc de tenue de route (ISO 4138, ISO 7401)](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Banc mouillé hauteur × vitesse et QSS mouillé](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Mesure de départ et faisabilité mouillée](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Scénario des bandes de référence](prompt-05.md) — À faire — dépend de 04
- [Prompt 06 — Calage sec de la Porsche GT3 R](prompt-06.md) — À faire — dépend de 05 — essai en jeu
- [Prompt 07 — Calage sec de la Mercedes](prompt-07.md) — À faire — dépend de 06 — essai en jeu
- [Prompt 13 — Calage sec de la Porsche Cup](prompt-13.md) — À faire — dépend de 06, 07 — essai en jeu
- [Prompt 08 — Calage mouillé des trois voitures](prompt-08.md) — À faire — dépend de 06, 07, 13 — essai en jeu
- [Prompt 09 — Bilan et point de décision du modèle d'eau](prompt-09.md) — À faire — dépend de 08
- [Prompt 10 — Protocole de calibrage documenté](prompt-10.md) — À faire — dépend de 09
- [Prompt 11 — Revue](prompt-11.md) — À faire — dépend de 10
- [Prompt 12 — Finalisation](prompt-12.md) — À faire — dépend de 11
