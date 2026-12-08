# Prompt 02 — Bandes dans la description de scène

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-format.md](contrat-format.md).

- Objectif et périmètre : sections « fichier » et « cœur et contrat d'hôte » du contrat. Aucun client.
- Fichiers de départ : `src/RacingGame.Frontend/Scene/RibbonLayout.cs` ; `Scene/Placement.cs` (`Read` ~129) ; `src/RacingGame.Host.Contract/SceneInfo.cs` (`RibbonInfo` ~20) ; `src/RacingGame.Host/SessionInfoBuilder.cs` ~93 ; `src/RacingGame.Host.Native/SceneDescriptionJson.cs` (`RibbonJson` ~95, ~145) ; `src/RacingGame.Physics.Headless/FrontiereSceneScenarios.cs` (`VerifyAppearance` ~39-72).
- Scénario : le compte `RibbonCount` ne porte plus que sur les types antérieurs à `WallFoot` ; ajouter la vérification que tout ruban `WallFoot` ou `WallBase` a au moins 2 lignes de même longueur et `PointsMeters` égal à la première.
- Scénarios d'itération : `RG_ONLY="équivalence scène de piste|description de scène|constantes de scène"`.
- Critère de sortie : scénarios verts, circuits sans `wallfoot.json` inchangés.
