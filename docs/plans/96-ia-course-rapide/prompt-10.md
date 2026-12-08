# Prompt 10 — Course IA : dépassement et défense

Modèle : Sonnet, thinking high (comportement fin, réglages à justifier par les scénarios)

Contrats à lire : [contrat-trafic.md](contrat-trafic.md).

- Objectif : compléter `RaceCraft` : choix du couloir de dépassement (intérieur du prochain virage engagé avant le freinage, sortie d'aspiration en ligne droite), engagement et abandon d'une tentative, défense d'une seule manœuvre selon `Aggression`, règle de la largeur de voiture jusqu'à la sortie du virage.
- Fichiers de départ : `src/RacingGame.AI/RaceCraft.cs`, `src/RacingGame.AI/LaneProfiles.cs` (prompt 09). Un réglage de constante du contrat est permis s'il est justifié par un scénario ; le consigner dans « Acquis » avec l'ancienne et la nouvelle valeur.
- Ne pas modifier `src/RacingGame.Physics.Headless/CourseIaScenarios.cs` ni ses seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=course IA|IA force`.
- Critère de sortie : tous les scénarios « course IA » verts ; « IA force : loi des chronos » toujours vert (solo non touché) ; banc `adversaires : coût` sans `FAIL`.
