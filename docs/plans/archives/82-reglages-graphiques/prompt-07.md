# Prompt 07 — Finalisation

Modèle : Haiku, thinking low

- Objectif : documentation, validation complète, archivage ; pas de nouvelle fonctionnalité. Une correction de code délicate est confiée à un sous-agent `sonnet` demandé explicitement.
- Documentation : `docs/ARCHITECTURE.md` (« Frontière client » : `IHostRenderSettings` porte aussi `RenderSetting` ; « Règles » : scénario « rendu : réglages traités par les deux clients ») ; `src/RacingGame.Host/README.md` (réglages fins, `render-settings.json` champ `settings`) ; `src/RacingGame.Launcher` README s'il existe (page « Graphismes ») ; `src/clients/RacingGame.Client.Godot` README s'il décrit `RenderQualitySettings`.
- Validation : suite headless complète, puis `./tools/verify-quick.ps1 -Client all` depuis la racine du worktree (`-ImportAssets` si des ressources restent à importer) ; Unreal absent : validation partielle signalée. Avant de proposer un essai Unreal : `./tools/unreal/prepare.ps1`, qui doit finir sans rien d'absent.
- Archivage et fin de plan : checklist de `docs/plans/README.md` (sauf fusion et push : non demandés).
- Essai en jeu à lister dans le compte rendu (Imola, Godot puis Unreal), chaque fois dans la page « Graphismes » puis relance :
  - échelle de rendu 50 % puis 100 % : image floue puis nette ; ligne `RG_RENDER_SETTINGS` du journal conforme ;
  - anticrénelage (Godot FXAA, SMAA, TAA ; Unreal TSR, TAA, Aucun) : bords des barrières ;
  - ombres Bas puis Ultra ; Godot distance d'ombre 150 m puis 800 m ; Unreal ombres virtuelles coupées ;
  - éclairage global Coupé ; reflets Bas puis Ultra sur route mouillée ;
  - herbe 0 % puis 100 % ; végétation 50 % puis 200 % ;
  - particules : densité 25 % puis 150 %, portée des gerbes 40 m, capacité 200 %, collision Aucune puis Complète (grains, mottes), éclairage des poussières coupé, fondu de proximité coupé (bord dur contre le sol) ;
  - limite 60 i/s et synchronisation verticale ; Unreal génération d'images x2 (si DLSS présent) ;
  - les effets réservés à Godot n'apparaissent pas dans la page sous Unreal ;
  - tout à « Préréglage » : rendu identique à avant le plan.
- Critère de sortie : tous les prompts `Fait`, `check_plans.py` sans erreur, suite complète et `verify-quick` verts (partiels signalés), plan archivé.
