# Prompt 03 — Recalibrage du profil `tire-row` de Sebring

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-scenario-choc.md](contrat-scenario-choc.md), [contrat-hysteresis.md](contrat-hysteresis.md).

- Objectif et périmètre : régler le profil `tire-row` du lot `tools/content/trackside/lots/sebring_physics.json` (courbe `forceCurve`, `compressionNsPerM`, `returnNsPerM`, `recoverySeconds`, nouveau `unloadEnergyFraction`) pour que `ChocPneus` passe ses deux cas, puis régénérer `content/stages/sebring/trackside_physics.json` par le générateur (commande : `python -I tools/content/trackside/build_physics_pilot.py --stage content/stages/sebring --corrections tools/content/trackside/lots/sebring_physics.json --output content/stages/sebring/trackside_physics.json`). Aucun changement de code C#. Pas encore de liaison automatique.
- Repères (Acquis du prompt 01) : l'amortissement de compression actuel domine le pic ; la courbe stocke trop peu. Point de départ suggéré : `compressionNsPerM` 4 000, `returnNsPerM` 2 000, η 0,1, `recoverySeconds` 3, courbe `(0, 0)`, `(0,3, 60 kN)`, `(0,7, 250 kN)`, `(1, 450 kN)`. Ajuster ensuite.
- Ne pas modifier `ChocPneusScenarios.cs`, `TireBarrierHysteresisScenarios.cs`, `TireBarrierScenarios.cs` ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`. Plages intenables (pic contre énergie retirée) : `Bloqué (plages intenables : <mesures des 3 meilleurs réglages>)`.
- Scénarios d'itération : `RG_ONLY=ChocPneus|TireBarrier`.
- Critère de sortie : `ChocPneus` vert aux deux vitesses ; Acquis : valeurs finales du profil et ligne de sortie de chaque cas. Essai en jeu (finalisation) : Sebring, frontal ~100 km/h sur `sebring-tires-5418`.
