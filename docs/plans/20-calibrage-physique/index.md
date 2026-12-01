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

- Prompt 01 : `CalibrationTargets.cs` et `docs/calibration-references.md` créés ; 31 identifiants, aucune bande modifiée.
- Prompt 02 : banc de tenue de route créé ; K sec R 40 m : GT3 R 0,194 °/g, Mercedes 0,254, Cup 0,217.
- Prompt 03 : banc mouillé et QSS créés. QSS sec slick : GT3 R 100,99 s, Mercedes 97,29 s, Cup 104,47 s. Pluie H2 à H4 : variation de 2,5 à 3,3 % seulement (saturation possible).
- Prompt 08 : calage mouillé non commité (vehicle.json, SPECIFICATIONS.md des 3 voitures, dans le worktree). W9/W10 hors (aquaplanage). Échecs : `TireCompoundScenarios` et `WetTireScenarios` (seuils).
- Prompt 13 : Cup sèche, D1 à D10 et C1 OK ; C2 268 km/h hors (est.). Essai en jeu à faire.
- Prompt 07 : Mercedes sèche, D1 à D10 et M1 OK ; W3 à W16 pour le prompt 08. Essai en jeu à faire.
- Prompt 06 : GT3 R sèche, D8 OK, D6 0,219 hors bande (bloquante, prompt 09). Essai en jeu à faire.
- Prompt 05 : 9 scénarios « calibrage réel » (échecs attendus = bandes hors de mesures-depart.md). Durée ~141 s pour 3 voitures.
- Prompt 04 : mesures dans `mesures-depart.md`. Faisabilité W16 oui (x = 0,5). Bloquantes hors bande : D6, D8, W8 à W10, W16 (GT3 R, Mercedes) ; Cup : D6, W8, W9, W16, W10/W11 NaN. QSS mouillé Cup dégénéré (~231 s).

## Prompts

- [Prompt 01 — Fiche de références sourcées](prompt-01.md) — Fait
- [Prompt 02 — Banc de tenue de route (ISO 4138, ISO 7401)](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Banc mouillé hauteur × vitesse et QSS mouillé](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Mesure de départ et faisabilité mouillée](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Scénario des bandes de référence](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Calage sec de la Porsche GT3 R](prompt-06.md) — Fait — dépend de 05 — essai en jeu
- [Prompt 07 — Calage sec de la Mercedes](prompt-07.md) — Fait — dépend de 06 — essai en jeu
- [Prompt 13 — Calage sec de la Porsche Cup](prompt-13.md) — Fait — dépend de 06, 07 — essai en jeu
- [Prompt 08 — Calage mouillé des trois voitures](prompt-08.md) — Bloqué (échec : seuils de scénarios existants à changer, refusé) — essai en jeu
- [Prompt 09 — Bilan et point de décision du modèle d'eau](prompt-09.md) — À faire — dépend de 08
- [Prompt 10 — Protocole de calibrage documenté](prompt-10.md) — À faire — dépend de 09
- [Prompt 11 — Revue](prompt-11.md) — À faire — dépend de 10
- [Prompt 12 — Finalisation](prompt-12.md) — À faire — dépend de 11
