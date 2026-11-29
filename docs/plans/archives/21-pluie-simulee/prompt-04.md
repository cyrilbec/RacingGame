# Prompt 04 — Adhérence, gravité et glissement

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-api.md](contrat-api.md), [contrat-forces.md](contrat-forces.md).

- Objectif : seuil d'accrochage par hystérésis (Furmidge, statique puis dynamique), poids sur la pente, intégration semi-implicite avec frottement visqueux, retour à l'arrêt. `Drag` et `a_vib` valent 0, `g_t = (0, −g sinθ)` (prompts 06 et 07).
- Fichiers de départ : `WindscreenDropPhysics.cs` (`AdhesionForceN`, `WetFactor`) ; `WindscreenDrops.cs` (méthode privée vide des forces) ; code nouveau dans `WindscreenDrops.Forces.cs` (classe partielle) ; facteur mouillé lu dans `Film.Thickness` à la cellule de la goutte. Le sillage reste à faire (prompt 10).
- Ne pas modifier `WindscreenDropScenarios.cs` ni `WindscreenScenarios.cs`, ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=pare-brise simulé : adhérence|pare-brise simulé : impacts|pare-brise simulé : budget` ; fin de prompt : headless complet.
- Critère de sortie : `adhérence et gravité`, `impacts`, `budget` verts ; seuls `traînée et écoulement`, `inertie et vibrations`, `coalescence` en échec.
