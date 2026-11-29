# Chantier « calibrage-physique » — index

Orchestrateur : Haiku, thinking low

Objectif : protocole de calibrage reproductible confrontant la Porsche 992 GT3 R et la Mercedes-AMG GT3 à des bandes réelles sourcées (sec, transitoires ISO, mouillé de 0,1 à 2,5 mm), puis calage des deux voitures par leurs données ; point de décision sur le modèle d'eau au prompt 09.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 20-calibrage-physique

## Règles communes

- Calage par les données seulement (manifestes, constantes d'eau de piste) ; aucun code de modèle ni effet synthétique. Mesure avant et après chaque levier.
- Bancs à 1000 Hz, fichiers neufs ; `CalibrationScenarios.cs` ne grossit pas.
- Prompt 09 `Bloqué (décision : option C)` : arrêt du plan, pas d'escalade ; reprendre `/write-plan` en mise à jour.
- Validation : exception au règlement de `AGENTS.md` ; du prompt 05 au prompt 08, seuls les échecs `calibrage réel` des bandes encore à caler sont admis en fin de prompt.

## Contrats figés

- [contrat-references.md](contrat-references.md) : bandes D, P, M, W, format de `CalibrationTargets`.
- [contrat-banc.md](contrat-banc.md) : manœuvres, formules, signatures de `HandlingBench`, `WetCalibrationBench`, `CalibrationQss`, sorties.
- [contrat-calage.md](contrat-calage.md) : leviers par bande, règles, scénarios intouchables.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Fiche de références sourcées](prompt-01.md) — À faire
- [Prompt 02 — Banc de tenue de route (ISO 4138, ISO 7401)](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Banc mouillé hauteur × vitesse et QSS mouillé](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Mesure de départ](prompt-04.md) — À faire — dépend de 03
- [Prompt 05 — Scénario des bandes de référence](prompt-05.md) — À faire — dépend de 04
- [Prompt 06 — Calage sec de la Porsche](prompt-06.md) — À faire — dépend de 05 — essai en jeu
- [Prompt 07 — Calage sec de la Mercedes](prompt-07.md) — À faire — dépend de 06 — essai en jeu
- [Prompt 08 — Calage mouillé des deux voitures](prompt-08.md) — À faire — dépend de 06, 07 — essai en jeu
- [Prompt 09 — Bilan et point de décision du modèle d'eau](prompt-09.md) — À faire — dépend de 08
- [Prompt 10 — Protocole de calibrage documenté](prompt-10.md) — À faire — dépend de 09
- [Prompt 11 — Revue](prompt-11.md) — À faire — dépend de 10
- [Prompt 12 — Finalisation](prompt-12.md) — À faire — dépend de 11
