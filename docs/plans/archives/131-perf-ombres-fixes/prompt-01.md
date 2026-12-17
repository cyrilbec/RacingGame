# Prompt 01 — Synchro avec le plan 128

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-preuves.md](contrat-preuves.md).

- Objectif : amener la branche sur la campagne, plan 128 intégré, et vérifier que ce que ce plan consomme existe. Aucun code à écrire.
- Étapes, dans le worktree :
  1. `git fetch origin`, puis `git merge --no-ff campagne/perf-affichage`. Conflit non trivial, ou `docs/plans/128-perf-socle-reglages` absent de l'arbre (ni dans `docs/plans/archives/`) : `Bloqué (information manquante : plan 128 non intégré)`.
  2. Vérifier par `Select-String` (une ligne par symbole, ABSENT sinon) : `StaticShadows = 114` dans `src/RacingGame.Host.Contract/HostRenderData.cs` ; `SunShadowCascades` et `SunShadowDistance` dans le même fichier ; `rg_host_render_setting_effective` dans `src/RacingGame.Host.Native/include/rg_host.h` ; `Decided` dans `src/clients/RacingGame.Client.Godot/Assembly/RenderSettingsApply.cs` ; `Decided` dans `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingRender.h` ou `RacingRender.cpp` ; un `case` `StaticShadows` neutre dans `RenderSettingsApply.cs` et dans `RacingRenderSettings.cpp` ; la ligne « Sans effet » de `StaticShadows` dans `src/RacingGame.Host/Options/OptionCatalog.RenderRules.cs`. Au moins un manquant : `Bloqué (échec : symboles du 128 manquants : …)` avec la liste.
  3. `dotnet build RacingGame.sln -c Debug --nologo -v q` puis `./tools/test.ps1 -Palier unit,architecture` : relever les échecs (hors les 7 `ImpactAudioTests`, tout autre échec est signalé comme préexistant s'il a lieu aussi sur `campagne/perf-affichage`, `git stash` interdit : comparer par `git worktree` ou `git show`).
  4. Contenu présent : `content/stages/sebring/sebring.glb` et le dossier `src/clients/RacingGame.Client.Godot/.godot` existent ; sinon `./tools/content/sync-assets.ps1` (copie, jamais d'import forcé). Toujours absents : `Bloqué (information manquante : contenu de Sebring ou cache d'import absent)`.
  5. `python -I tools/check_plans.py` : aucune erreur.
- Critère de sortie : le commit de fusion existe ; build 0 erreur ; palier sans nouvel échec ; liste des symboles du 128 avec leur signature exacte de `Decided` (Godot, Unreal) dans le compte rendu, pour « Acquis ».
