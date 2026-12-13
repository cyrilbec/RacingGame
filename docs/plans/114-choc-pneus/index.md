# Chantier « choc-pneus » — index

Orchestrateur : Haiku, thinking low

Objectif : choc contre les piles de pneus progressif et peu rebondissant (hystérésis, recalibrage) sur Sebring, Daytona, Long Beach et Road Atlanta, derrière l'option `simulation.tireBarriers` qui, coupée, rend les pneus rigides au bit près ; 2 000 Hz tenus.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 114-choc-pneus

## Règles communes

- Prérequis : plan 113 fusionné dans `main` ; le prompt 01 fusionne `origin/main` et s'arrête sinon.
- Scénarios intouchables une fois écrits : `ChocPneusScenarios.cs`, `TireBarrierScenarios.cs`, `TireBarrierHysteresisScenarios.cs`, `TireBarrierOptionScenarios.cs` et leurs seuils.
- Sans `unloadEnergyFraction` dans un profil, le solveur des barrières reste identique au bit ; aucun nom de circuit en dur dans le code.
- Aucun changement client ni de contrat de frontière.
- Validation : exception à `AGENTS.md` ; `RG_ONLY` à chaque prompt, suite complète et `verify-quick` au dernier.

## Contrats figés

- [contrat-scenario-choc.md](contrat-scenario-choc.md) : scénario `ChocPneus`, mesures et plages.
- [contrat-hysteresis.md](contrat-hysteresis.md) : champ `unloadEnergyFraction`, modèle, cas numériques, scénarios.
- [contrat-option.md](contrat-option.md) : option `simulation.tireBarriers`, effet, garantie au bit.
- [contrat-generateur.md](contrat-generateur.md) : `--auto-link tireBarrier`, rejets, manifestes des 4 circuits.
- [contrat-banc.md](contrat-banc.md) : coût par circuit, règle et contrat d'élagage.

## Acquis

- Prompt 01 : `ChocPneus` v0=27,78 : pic 83,3 g (échoue, plage 50 g), e=0,069, énergie 1,000, durée 0,069 s, compression 0,691 ; v0=15,00 : pic 44,8 g (passe).
- Prompt 01 : `ChocPneus rigide` v0=27,78 : pic 293,9 g ; v0=15,00 : pic 158,8 g.
- Prompt 01 : énergie 1,000 partout : la butée n'est jamais atteinte (v_butée = 0 par contrat), plage non discriminante tant qu'elle ne l'est pas.

## Prompts

- [Prompt 01 — Scénario « choc pneus » et mesure de référence](prompt-01.md) — Fait
- [Prompt 02 — Hystérésis des barrières de pneus](prompt-02.md) — À faire — dépend de 01 — vague 1, parallélisable
- [Prompt 05 — Générateur : liaison automatique des piles de pneus](prompt-05.md) — À faire — dépend de 01 — vague 1, parallélisable
- [Prompt 03 — Recalibrage du profil `tire-row` de Sebring](prompt-03.md) — À faire — dépend de 02, 05 — essai en jeu
- [Prompt 04 — Option launcher « barrières de pneus déformables »](prompt-04.md) — À faire — dépend de 03
- [Prompt 06 — Manifestes des 4 circuits avec piles de pneus](prompt-06.md) — À faire — dépend de 03, 05
- [Prompt 07 — Banc 2 000 Hz par circuit avec barrières](prompt-07.md) — À faire — dépend de 04, 06
- [Prompt 08 — Élagage des barrières (conditionnel)](prompt-08.md) — À faire — dépend de 07
- [Prompt 09 — Revue du diff](prompt-09.md) — À faire — dépend de 08
- [Prompt 10 — Finalisation](prompt-10.md) — À faire — dépend de 09 — essai en jeu

