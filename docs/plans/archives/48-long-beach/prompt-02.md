# Prompt 02 — Import de Long Beach

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-import.md](contrat-import.md).

- Objectif : produire `content/stages/long_beach/` par la commande du contrat, contrôler le rapport et `physics_road_surface.kn5`, mettre à jour les références des scénarios.
- Avant : `./tools/content/sync-assets.ps1` dans le worktree ; client C# compilé (`dotnet build` Debug) et HDR `assets/sky/` copié depuis le dépôt principal s'il manque (constat du plan 47).
- Étape « cartes », « godot » ou « Hauteurs » en échec, ou import Godot qui dépasse 60 min : `Bloqué` avec le chemin du journal, ses 10 dernières lignes et la taille du GLB. Ne pas contourner avec `-SkipMaps` ni réduire les textures.
- Contrôle `physics_road_surface.kn5` : section du contrat ; script jetable dans le dossier temporaire de session, pas dans le dépôt.
- Références : `src/RacingGame.Physics.Headless/FrontiereRejeuScenarios.cs` (`StageCountReference` + 1, `StageIdsReference` avec `long_beach` dans l'ordre produit par le catalogue) ; `JsonContextScenarios.cs` : ajouter la seule clé `stage:long_beach` avec l'empreinte affichée par l'échec. Échec « json » sur une clé `vehicle:*` : préexistant (fichiers locaux), le signaler sans le recaler.
- Droits : `attribution.json` nomme l'auteur « turtle » et le mod ; `git status` ne montre ni GLB ni texture.
- Documentation : sous-section « Long Beach » dans `content/stages/README.md`, à côté de Daytona : commande, longueur, avertissements retenus, exclusions et leur raison.
- Scénarios d'itération : `RG_ONLY=json|frontière` ; contrôle `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles --stages content/stages --stage long_beach`.
- Critère de sortie : résultat attendu du contrat, contrôles verts. « Acquis » : longueur de route, avertissements, nombre d'obstacles, taille du GLB, stations de départ et de porte, écart de `physics_road_surface` et décision.
