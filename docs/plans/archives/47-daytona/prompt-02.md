# Prompt 02 — Import de Daytona

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-import.md](contrat-import.md).

- Objectif : produire `content/stages/daytona/` par la commande du contrat (sans `-FollowSlope`), contrôler le rapport, mettre à jour les références des scénarios.
- Avant : `./tools/content/sync-assets.ps1` dans le worktree.
- Si l'étape « cartes », « godot » ou « Hauteurs » échoue : `Bloqué` avec le chemin du journal et ses 10 dernières lignes. Ne pas contourner avec `-SkipMaps`.
- Références : `src/RacingGame.Physics.Headless/FrontiereRejeuScenarios.cs` ~27-29 (`StageCountReference` = 3, `StageIdsReference` avec `daytona`, dans l'ordre produit par le catalogue) ; `JsonContextScenarios.cs` ~22-30 : ajouter la seule clé `stage:daytona` avec l'empreinte affichée par l'échec.
- Droits : vérifier que `attribution.json` nomme l'auteur ; ne suivre par git ni GLB ni texture (`git status`).
- Documentation : sous-section « Daytona » dans `content/stages/README.md`, à côté de Sebring (~73-125) : commande, longueur obtenue, avertissements retenus.
- Scénarios d'itération : `RG_ONLY=json|frontière` ; contrôle `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles --stages content/stages --stage daytona`.
- Critère de sortie : résultat attendu du contrat, contrôles verts. Compte rendu et « Acquis » : longueur de route, nombre d'avertissements, taille du GLB, station de départ.
