# Prompt 02 — Garde-fou : catalogue par moteur et deux clients (en échec)

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-reglages.md](contrat-reglages.md).

- Objectif : écrire les deux scénarios du garde-fou. Ils échouent jusqu'aux prompts 03 (catalogue), 04 (Godot) et 05 (Unreal) : c'est attendu. Ne toucher à aucun code de production.
- Fichiers de départ : nouveau `src/RacingGame.Physics.Headless/RenduReglagesScenarios.cs` ; modèle à suivre : `VocabulaireScenarios.VerifyBothClients` (~166-209 : `GameHostScenarios.FindClientSources`, `FrontiereMateriauxScenarios.CodeLines`, `FrontiereMateriauxScenarios.RepoRoot`) ; catalogue sur un dossier temporaire comme `OptionsScenarios.Dossier` (~58) avec `new DirectoryHostContent(root, dossier, moteur)` ; inscription dans `Program.cs` après la ligne « vocabulaire : deux clients » (~447).
- Scénario « rendu : catalogue par moteur », pour `HostEngine.Godot` puis `HostEngine.Unreal` :
  - les groupes `render-image`, `render-light`, `render-world` sont dans `Groups` ;
  - chaque `HostRenderSetting` a le descripteur `RenderSettingTable.OptionId(s)`, `OptionKind.Choice`, `OptionApply.NextStart`, du groupe du contrat ; `GetState().Visible == RenderSettingTable.AppliesTo(s, moteur)` ; premier choix `auto` ; les autres choix sont exactement ceux de la table ;
  - chaque `HostRenderEffect` : `render.fx.<nom en minuscules>` visible sauf s'il est dans `GodotOnlyEffects` et que le moteur n'est pas Godot ;
  - écriture : `Set(OptionId(ResolutionScale), "85")` puis `HostSettings` du même dossier relit 85 ; `"auto"` relit -1.
- Scénario « rendu : réglages traités par les deux clients » (sources sans commentaires) :
  - Godot (`*.cs` du client, hors `obj`/`bin`) : `case HostRenderSetting.<Nom>` présent si `AppliesTo(s, Godot) && !AppliedByHost(s)`, absent sinon ; `HostRenderEffect.<Nom>` présent pour chaque effet ;
  - Unreal (`src/clients/RacingGame.Client.Unreal/Source/**/*.cpp|.h`, commentaires `//`) : `case RG_HOST_RENDER_SETTING_<NOM>` présent si `AppliesTo(s, Unreal) && !AppliedByHost(s)`, absent sinon ; `RG_HOST_RENDER_EFFECT_<NOM>` présent pour chaque effet hors `GodotOnlyEffects`, absent pour ceux-ci ;
  - `src/RacingGame.Host.Native/include/rg_frame_view.h` définit `RG_HOST_RENDER_SETTING_<NOM>` et `RG_HOST_RENDER_EFFECT_<NOM>` à leur rang ;
  - `<NOM>` : majuscules de la règle `NativeHeaderWriter.Snake` (recopier la règle dans le scénario, 10 lignes) ;
  - message d'échec : la liste « sans case Godot », « case Godot en trop », « sans case Unreal », « en trop Unreal ».
- Scénarios d'itération : `RG_ONLY=rendu :` (les deux doivent échouer avec des messages lisibles, pas d'exception de compilation ni de réflexion).
- Critère de sortie : build vert ; les deux scénarios échouent sur les seules lignes attendues (catalogue absent, cases absents) ; le reste de la suite headless inchangé.
