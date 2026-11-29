# Prompt 03 — Impacts de pluie et éclatement

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-api.md](contrat-api.md), [contrat-impacts.md](contrat-impacts.md).

- Objectif : pluie directe sur la vitre (distribution, vitesse terminale, flux −V_rel·n, impacts, seuil de Weber), selon le contrat, sans rien décider.
- Fichiers de départ : `src/RacingGame.Physics/Presentation/WindscreenDropPhysics.cs` (cinq fonctions du contrat impacts) ; `WindscreenDrops.cs` (méthode privée vide des impacts, appelée par le sous-pas) ; code nouveau dans `WindscreenDrops.Impacts.cs` (classe partielle) ; tableaux de 16 classes alloués au constructeur.
- Ne pas modifier `src/RacingGame.Physics.Headless/WindscreenDropScenarios.cs` ni `WindscreenScenarios.cs`, ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=pare-brise simulé : impacts|pare-brise simulé : budget` ; fin de prompt : headless complet.
- Critère de sortie : `impacts` et `budget` verts ; seuls `adhérence et gravité`, `traînée et écoulement`, `inertie et vibrations`, `coalescence` restent en échec.
