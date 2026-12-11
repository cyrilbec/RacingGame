# Prompt 08 — Élagage des barrières (conditionnel)

Modèle : Sonnet, thinking high (déterminisme au bit, zéro allocation)

Contrats à lire : [contrat-banc.md](contrat-banc.md).

- Condition : lire le verdict du prompt 07 dans « Acquis ». « inutile » : aucun code, statut `Fait`, Acquis « élagage inutile : <max µs> ». « requis » : suite du prompt.
- Objectif et périmètre : sphères englobantes, voisines coplanaires CSR, drapeau `UseBarrierCulling`, scénario `TireBarrierCullingFingerprint`, selon le contrat ; puis relancer le banc sur le circuit le plus coûteux.
- Fichiers de départ : `src/RacingGame.Session/PhysicsSession.TireBarriers.cs` (`ConfigureTireBarriers` 19-28, `AdvanceTireBarriers` 30-72, `AddTireContact` 74-100, `OwnsTireSupport` 102-121).
- Ne pas modifier `ChocPneusScenarios.cs`, `TireBarrierScenarios.cs`, `TireBarrierHysteresisScenarios.cs`, `TireBarrierOptionScenarios.cs` ni leurs seuils.
- Scénarios d'itération : `RG_ONLY=TireBarrier|ChocPneus`.
- Critère de sortie : scénarios verts, `TireBarrierCullingFingerprint` compris ; coût ≤ 15 µs par pas et pas d'`AVERT` au repos sur les 4 circuits ; Acquis : µs avant / après par circuit.
