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
- Prompt 02 : `TireBarrierDefinition.HysteresisAverageForceNewtons(start, end, peak)` avec `ResidualMeters(peak)` et `HysteresisForceNewtons(c, peak)` ; paramètre `unloadEnergyFraction` (0 = chemin actuel ; hors ]0 ; 0,5] = `InvalidDataException`) ; état 2·n flottants avec η, contrôle `0 ≤ c ≤ p ≤ course`.
- Prompt 02 : cas du contrat vérifiés (r(0,5)=0,45 m ; moyennes 25 000 / 45 000 / 0 N ; 1 250 J restitués) ; passivité : 1 469 J restitués pour 1 894 J admis au dernier cycle.
- Prompt 02 : empreinte `Legacy` (2 000 pas, 28 m/s) = `121b4321664b1756b43d2947dbe1fac6b40f1274afc5e16ac3ec4147ba7c178b` relevée avant changement du solveur.
- Prompt 05 : option `--auto-link tireBarrier` (`--families mobile,tireBarrier`) ; liés auto Sebring 172, Daytona 1, Long Beach 14, Road Atlanta 83 ; rejet principal : conflit (Sebring 309) ou GLB absent (Daytona 67, Long Beach 138, Road Atlanta 96). Aucun manifeste de `content/` régénéré.
- Prompt 03 : profil `tire-row` : courbe normalisée (0 ; 300 kN à 0,05 ; 460 kN à 0,3 ; 495 kN à 1), `compressionNsPerM` 2000, `returnNsPerM` 2000, `recoverySeconds` 3, `unloadEnergyFraction` 0,1 ; course 1,07 m.
- Prompt 03 : `ChocPneus` v0=27,78 : pic 49,3 g (sous 50 g), compression 1,001 m (marge 0,07 m) ; v0=15,00 : pic 37,3 g. Contrôles `ChocPneus|TireBarrier` verts.
- Prompt 06 : barrières écrites Sebring 126 auto + 1 manuelle, Daytona 1, Long Beach 0, Road Atlanta 51. Rejets : conflit (Sebring 309, Daytona 0, Long Beach 46, Road Atlanta 69), GLB absent (Sebring 14, Daytona 67, Long Beach 138, Road Atlanta 96), course/approche (Sebring 6, Daytona 3, Long Beach 113, Road Atlanta 23), rangée incomplète (Sebring 21, Daytona 13, Long Beach 28, Road Atlanta 8), collision source hors couche avant butée (Sebring 243, Daytona 12, Long Beach 274, Road Atlanta 98) : rejet ajouté au générateur sur décision de l'utilisateur.
- Prompt 07 : coût ``AdvanceTireBarriers`` à l'arrêt / en roulant : Sebring 127 barrières 119,0 / 49,3 µs ; Road Atlanta 51, 78,1 / 19,3 µs ; Daytona 1, 2,0 / 0,5 µs ; Long Beach 0, 0,1 / 0,0 µs. Élagage requis (Sebring et Road Atlanta au-dessus de 15 µs/pas à l'arrêt). Banc ``banc barrières <id> 2 000 Hz``, 2 000 Hz tenus sur Sebring et Road Atlanta.
- Prompt 07 : un AVERT de cadence au premier passage Daytona, non reproduit au repos. « En roulant » non vérifié près des barrières.
- Prompt 08 : élagage par sphères englobantes et voisines coplanaires (drapeau interne ``UseBarrierCulling``), au bit près. Coût ``AdvanceTireBarriers`` à l'arrêt avant → après : Sebring 119,0 → 8,4 µs, Road Atlanta 78,1 → 4,2 µs, Daytona 2,0 et Long Beach 0,1 inchangés ; 2 000 Hz tenus.
- Prompt 08 : ``TireBarrierCullingFingerprint`` égal avec et sans élagage sur Daytona et Sebring. ``barrières pneus : manifeste et repli`` échoue sans message, déjà avant le prompt 08 (préexistant, à examiner en prompt 10).
- Prompt 09 : revue du diff sans correction : passivité, chemin sans ``unloadEnergyFraction`` inchangé, option coupée sans effet sur ``mobile``/``rigid``, zéro allocation dans ``Step``, aucun nom de circuit en dur.
- Prompt 09 : ``SimulationSettingsView`` (contrat du lanceur, ``RacingGame.Host.Contract.Launcher``) étendu de ``TireBarriers`` avec défaut ; à trancher au prompt 10 (frontière client).
- Prompt 06 : sans diagnostic au chargement sur les 4 circuits. Test de rejet non vu échouer avant le changement (à vérifier en finalisation). Long Beach passe à 0 barrière : à regarder en essai.
- Prompt 10 : documentation ajoutée (`docs/ARCHITECTURE.md`, `tools/content/trackside/README.md`) ; suite headless et `verify-quick` non lancées (demande de l'utilisateur) ; archivé sans leur passage. Essai en jeu restant.
- Prompt 04 : option `simulation.tireBarriers` (réglage `SimulationSettings.TireBarriers`, `ControlsService.SetTireBarriers`, paramètre `includeTireBarriers` de `TireBarrierManifest.Load`).
- Prompt 04 : `TireBarrierOptionOff` Sebring : option coupée = manifeste sans `tireBarrier`, empreinte identique sur 2 000 pas ; `TireBarrier|ChocPneus|Options` : 26 contrôles verts.

## Prompts

- [Prompt 01 — Scénario « choc pneus » et mesure de référence](prompt-01.md) — Fait
- [Prompt 02 — Hystérésis des barrières de pneus](prompt-02.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 05 — Générateur : liaison automatique des piles de pneus](prompt-05.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 03 — Recalibrage du profil `tire-row` de Sebring](prompt-03.md) — Fait — dépend de 02, 05 — essai en jeu
- [Prompt 04 — Option launcher « barrières de pneus déformables »](prompt-04.md) — Fait — dépend de 03
- [Prompt 06 — Manifestes des 4 circuits avec piles de pneus](prompt-06.md) — Fait — dépend de 03, 05
- [Prompt 07 — Banc 2 000 Hz par circuit avec barrières](prompt-07.md) — Fait — dépend de 04, 06
- [Prompt 08 — Élagage des barrières (conditionnel)](prompt-08.md) — Fait — dépend de 07
- [Prompt 09 — Revue du diff](prompt-09.md) — Fait — dépend de 08
- [Prompt 10 — Finalisation](prompt-10.md) — Fait (suite headless et verify-quick non lancées, sur demande) — dépend de 09 — essai en jeu




