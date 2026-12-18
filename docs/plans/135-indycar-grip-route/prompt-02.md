# Prompt 02 — Phase 1 · Scénarios de discrimination

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mesures.md](contrat-mesures.md), [contrat-physique.md](contrat-physique.md).

Inventorier tests/RacingGame.Reference.Tests/Lents/FfbColumnTests.cs (SignedColumnOnRampAndRelease), FfbDeliveryTests.cs (PhysicalOutput) et tests/RacingGame.Physics.Tests/Pneus/TireBrushScenarios.cs (Curves). Réutiliser leurs montages. Compléter uniquement les lacunes par IndyGripRouteTests.cs sous Lents et des cas unitaires purs pour les identités du contrat.

Couvrir G1, G2, R1, R2 et V1. Pour R1 comparer le tracé plat, le profil géométrique connu et la texture seule. En R2 réutiliser le repère du témoin, jamais celui de la variante. Vérifier que décaler artificiellement une trace de deux échantillons de 1 ms dans le test donne un retard de 2 ms et que la comparaison identique donne zéro.

Itération sur reference avec IndyGripRoute et unit avec TireBrush. Exiger une suite témoin verte. Pour chaque anomalie constatée, préparer le cas de reproduction et démontrer son échec avant la correction correspondante. Ne pas enregistrer un faux succès ni laisser un test rouge dans la référence commune. Livrer noms des tests, métriques, incertitudes et plages gelées.
