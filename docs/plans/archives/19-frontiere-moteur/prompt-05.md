# Prompt 05 — Contenu et catalogues sans Godot

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-contenu.md](contrat-contenu.md).

- Objectif et périmètre : section « Accès au contenu » du contrat. Créer `IContentStore`, `DirectoryContentStore`, et `Frontend.Content.VehicleCatalog`/`StageCatalog` ; créer `GodotContentStore` côté client ; réduire `Client/Vehicle/VehicleCatalog.cs` et `Client/Track/StageCatalog.cs` à des adaptateurs (ou les supprimer si les menus peuvent appeler directement la version Frontend).
- Fichiers de départ : `src/RacingGame.Client/Vehicle/VehicleCatalog.cs`, `src/RacingGame.Client/Track/StageCatalog.cs`, `src/RacingGame.Client/Vehicle/VehiclePackageLoader.cs` (lecture du manifeste), `src/RacingGame.Session/StagePackage.cs` (`Read(Func<string, Stream>)` ~37 : lui passer `store.OpenRead`).
- Tests d'abord : scénario « frontend : catalogues » du contrat (`src/RacingGame.Physics.Headless/FrontendContentScenarios.cs`), enregistré dans `Program.cs`.
- Comportement à conserver : mêmes entrées, même ordre, mêmes messages d'erreur dans les menus. La validation par `ResourceLoader.Exists` reste dans le client.
- Scénarios d'itération : `RG_ONLY=frontend : catalogues` ; fin de prompt : headless complet.
- Critère de sortie : scénario vert ; dans `VehicleCatalog`/`StageCatalog` du client, plus de `DirAccess` ni de parcours de dossiers (grep) ; fichiers sous 500 lignes.
