# Prompt 03 — Cœur : amplitudes publiées et hauteur brute des dents

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-coeur.md](contrat-coeur.md).

- Objectif : publier les amplitudes de relief et la hauteur brute des dents par le cœur, physique identique au bit.
- Fichiers de départ : `src/RacingGame.Physics/Track/KerbTeeth.cs` (`KerbTeethField.TrySample`), `src/RacingGame.Session/StagePackage.cs` (lecture de `kerbs.json`), `src/RacingGame.Host.Contract/SceneConstants.cs` (`PresentationConstants`), `src/RacingGame.Host.Native/Exports.Content.cs` (modèle : `rg_content_describe_stage`), `src/RacingGame.Host.Native/include/rg_host.h` (`RG_API_VERSION`, déclarations, constantes publiées), `src/RacingGame.Host.Contract/IHostServices.cs`, `src/RacingGame.Physics.Headless/KerbTeethScenarios.cs`, `src/RacingGame.Physics.Headless/NativeHostScenarios.cs` (`VerifySceneDescription`).
- Tests d'abord :
  - « dents : hauteur de surface » (dans `KerbTeethScenarios.cs`) : les cinq cas du contrat à 1e-6 m ;
  - « natif : hauteurs des dents » (dans `NativeHostScenarios.cs`) : Sebring, 1 000 points répartis le long et en travers des bandes (lus par `StagePackage`) ; l'export rend exactement `SurfaceHeight` (égalité au bit), au moins un point à 8 mm ± 1e-6 ; daytona sans erreur ; spéciale sans `kerbs.json` (imola_2024) → zéros.
- Code : `KerbTeethField.SurfaceHeight`, constantes, export et déclaration C, version d'API 28. Si l'en-tête est produit par `src/RacingGame.HeaderGenerator`, le régénérer par `--write` (jamais à la main) et vérifier `--check`.
- Ne pas modifier `TrySample` ni les scénarios « dents » existants et leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=dents|natif : description de scène|natif : hauteurs des dents|frontière : constantes de présentation|frontière : formules en double`.
- Critère de sortie : scénarios ci-dessus verts ; build des projets touchés sans avertissement nouveau.
- Acquis à proposer : signature exacte de l'export, noms des constantes dans `rg_host.h`, noms des deux scénarios.
