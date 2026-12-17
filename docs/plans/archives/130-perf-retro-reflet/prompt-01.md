# Prompt 01 — Synchro avec la base (plan 128 intégré)

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-preuves.md](contrat-preuves.md).

- Objectif : amener le plan 128 (et 129) dans la branche, compiler, vérifier que ses symboles existent. Aucun autre changement de code.
- Étapes (worktree courant, chemins absolus) :
  1. `git merge --no-ff campagne/perf-affichage -m "merge: campagne/perf-affichage (plans 128 et 129) dans feature/perf-retro-reflet"`. Conflit : `git merge --abort` puis `Bloqué (échec : conflit dans <fichiers>)`.
  2. Vérifier par `Grep` (un symbole absent = `Bloqué (information manquante : <symbole>)`, sans rien créer) : `MirrorCadence`, `MirrorContent`, `MirrorShadows` dans `src/RacingGame.Host.Contract/HostRenderData.cs` ; `RenderScheduleView` et `SmallSceneryMeters` dans `src/RacingGame.Host.Contract/` ; `RenderScheduleState` (`MirrorsDue`, `ProbeDue`) et `Decided` dans `src/clients/RacingGame.Client.Godot/Assembly/` ; `MirrorsDue` dans `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingRenderSchedule.h` ; `Decided` dans `RacingRenderSettings.h` du même dossier ; `RG_SMALL_SCENERY_METERS` dans `src/RacingGame.Host.Native/include/rg_host.h` ; `tools/unreal/perf-unreal.ps1` ; `ALLOC` dans `tools/godot/nettrace_spikes.cs`.
  3. `dotnet build RacingGame.sln -c Debug --nologo -v q`, puis `./tools/test.ps1 -Palier unit,architecture` (7 échecs `ImpactAudioTests` préexistants : à signaler, pas à corriger).
- Pas de commit supplémentaire : le commit de fusion suffit.
- Critère de sortie : preuve 1. Compte rendu : hash de la fusion, liste des symboles trouvés (une ligne), résultat du palier. Acquis proposé : noms exacts de `RenderScheduleState` et de `Decided` côté Godot et Unreal tels que lus.
