# Prompt 11 — Godot, lot 2 : assemblage, piste, catalogues, réglages

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-interfaces.md](contrat-interfaces.md), [contrat-inventaire.md](contrat-inventaire.md).

- Objectif : rebrancher sur le contrat `Assembly/` (`GodotContentStore`, `LegacySettingsImporter`, `RenderQualitySettings`, `SessionSetup`, `VehicleAssembler`, `WorldEnvironmentBuilder`, ...) et `Track/` (19 fichiers : `StageCatalog`, `WeatherMenuSettings`, `RubberLevelSettings`, `GroundFieldTextures`, `RoadStateTextures`, `GrassBlades`, `RoadRibbons`, `RoadScatter`, `TracksideField`, `VergeField`, vérificateurs `*Verifier`).
- Remplacements : `HostSettings.X(...)` statique par `ClientHost.Services.Settings` ou `.Catalog` ; `GodotContentStore : HostContent` par `IContentSource` ; `DirectoryHostContent`, `HostPaths`, `HostUserData`, `UserDataMigration` par `Services.UserData` ; `SceneRules` par `Services.Presentation.SceneRules` ; `WetTrackVerifier.OpenHost` et vérificateurs créent leur session par `Services.CreateSession`. `SceneRules` est appelé au chargement de la scène : un appel par lot si l'inventaire le marque par élément (hachages de placement), jamais dans une boucle d'image.
- Ne pas déplacer de règle dans le client : une valeur manquante est lue par une méthode d'interface existante ou `Bloqué (contrat : …)`.
- Le csproj n'est pas modifié (prompt 13). Contrôle de lot comme au prompt 10, sur ces deux dossiers : 0 identifiant de type de l'hôte hors contrat.
- Aucun test Godot. Build : `dotnet build src/clients/RacingGame.Client.Godot/RacingGame.Client.Godot.csproj -c Debug --nologo -v q`.
- Scénarios d'itération : `RG_ONLY=frontière : accès directs|frontière : champs consommés|frontière : client image seule|réglages|options|contrat d'hôte : jetons|architecture`.
- Critère de sortie : build 0 erreur ; scénarios verts ; contrôle de lot à 0 ; fichiers rebranchés au compte rendu ; commit.
