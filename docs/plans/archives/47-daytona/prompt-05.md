# Prompt 05 — Activation sur Daytona

Modèle : Haiku, thinking low

Contrats à lire : [contrat-contact-pente.md](contrat-contact-pente.md).

- Objectif : activer le patch suivant la pente sur Daytona seul.
- Ajouter la ligne `"tirePatchFollowsSlope": true` à `content/stages/daytona/stage.json`, après `preferEarlierTerrainTriangles`, sans autre changement. Ne pas toucher Imola ni Sebring.
- Recaler la seule clé `stage:daytona` de `src/RacingGame.Physics.Headless/JsonContextScenarios.cs`.
- Documentation : dans la sous-section Daytona de `content/stages/README.md`, ajouter `-FollowSlope` à la commande d'import (un réimport avec `-Force` doit garder la clé) ; ligne pour la clé dans la description de `stage.json` (~63).
- Scénarios d'itération : `RG_ONLY=json|dévers` et contrôle `--vehicles content/vehicles --stages content/stages --stage daytona`.
- Critère de sortie : contrôles verts. Essai en jeu à demander : 911 Cup, entrer dans le relevé du virage 1, à fond puis à mi-vitesse.
