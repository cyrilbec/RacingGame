# Prompt 06 — Godot : film d'eau, matériaux de carrosserie, traces de pneus

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-conception.md](contrat-conception.md) (section E), [contrat-preuves.md](contrat-preuves.md).

- Objectif : supprimer les allocations par image de `VehicleSurfaceMaterials` (via `VehicleSurfaceState`/`WaterFilm`) et de `SkidMarkRenderer.Upload`, sans changer l'image produite.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Vehicle/WaterFilm.cs` (`WaterFilm.Texture`, création des `SubViewport`, `SetShaderParameter(UniformPrev, …)`), `src/clients/RacingGame.Client.Godot/Vehicle/VehicleSurfaceState.cs` (`Push`, `Present`), `src/clients/RacingGame.Client.Godot/Vehicle/VehicleSurfaceMaterials.cs` (`ApplySurfaceState`, `SetDiscGlow`, `Update`), `src/clients/RacingGame.Client.Godot/Vehicle/OpponentVehicleView.cs` (autre appelant de `ApplySurfaceState`), `src/clients/RacingGame.Client.Godot/Track/SkidMarkRenderer.cs` (`Drain`, `Upload`, `Chunk`), `src/clients/RacingGame.Client.Godot/Track/SkidMarkVerifier.cs`, `artifacts/perf-allocations/base.md` (sites `ALLOC` de la base, si présent dans le worktree ; sinon se fier à la liste du compte rendu du prompt 02).
- Étapes :
  1. `WaterFilm` : conserver les deux `ViewportTexture` (section E). Si la base désigne une autre cause pour `VehicleSurfaceMaterials` (ex. conversion d'un `Projection` ou d'un `Variant`), corriger celle-là, par un champ réutilisé ou un `StringName` déjà mis en cache.
  2. `SkidMarkRenderer.Upload` : tableaux de travail par bloc, `ArrayMesh` réutilisé (section E). L'image produite ne change pas : `QuadCount()` du banc `SkidMarkVerifier` reste 75 et les sommets visibles sont les mêmes.
  3. Aucune autre modification de rendu ; les `Dictionary`, listes et fermetures de ces quatre fichiers qui ne sont pas appelés par image restent.
- Validation : `dotnet build RacingGame.sln -c Debug` puis `./tools/test.ps1 -Palier unit,architecture`. Les mesures Godot sont au prompt 09 (aucun Godot ici).
- Critère de sortie : build et paliers verts ; relecture : plus aucun appel `GetTexture()` ni `ToArray()` dans les chemins par image de ces fichiers ; le compte rendu liste ce qui a été changé et la cause retenue pour `VehicleSurfaceMaterials`. Commit des trois à quatre fichiers touchés.
