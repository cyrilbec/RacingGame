# Prompt 06 — Traînée et carte d'écoulement

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-api.md](contrat-api.md), [contrat-forces.md](contrat-forces.md).

- Objectif : traînée aérodynamique ½ρV² sur chaque goutte avec le champ d'écoulement précalculé (stagnation en bas, accélération centrale, évasement vers les montants, sillage des balais parqués, aspiration en haut).
- Fichiers de départ : `WindscreenDropPhysics.cs` (`FrontalAreaFactor`, `DragForceN`, `AirflowFactors`) ; `WindscreenAirflow.cs` (nœuds 65 × 33 au constructeur, `Sample` bilinéaire) ; `WindscreenDrops.Forces.cs` (remplacer `Drag = 0` par la traînée sur `U` puis `U − v`, contrat forces).
- Ne pas modifier `WindscreenDropScenarios.cs` ni `WindscreenScenarios.cs`, ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=pare-brise simulé : traînée|pare-brise simulé : adhérence|pare-brise simulé : budget` ; fin de prompt : headless complet.
- Critère de sortie : `traînée et écoulement` vert, `adhérence et gravité`, `impacts`, `budget` toujours verts ; seuls `inertie et vibrations`, `coalescence` en échec. Essai en jeu à lister : gouttes immobiles sous ~70 km/h, qui remontent et s'écartent vers les montants au-delà.
