# Contrat — registre des clients et couverture du contrat

Lu par les prompts 01, 02 et 11. Un prompt peut ajouter, pas renommer.

## Registre (`src/RacingGame.Physics.Headless/ClientRegistry.cs`, nouveau)

- `internal sealed record ClientSource(string Name, string Language, IReadOnlyList<string> Roots, IReadOnlyList<string> ExcludedFiles)`.
- `internal static class ClientRegistry { internal static IReadOnlyList<ClientSource> All; }` : deux entrées.
  - `Godot` : langage `cs`, racine `src/clients/RacingGame.Client.Godot` (sans `obj`, `bin` ni jonctions `vehicles`, `stages`, `surfaces`, `vegetation`, `trackside`).
  - `Unreal` : langage `cpp`, racines `src/clients/RacingGame.Client.Unreal/Source` et `tools/unreal` (`.py`) ; fichier exclu de toute preuve de lecture : `RacingViewReadout.cpp`.
- Ajouter un 3e client = une entrée et un lecteur par langage (`IClientReader`) ; aucun scénario ne nomme `Godot` ni `Unreal` en dehors du registre.

## Lecteurs

- `interface IClientReader { bool ReadsViewField(string path); bool UsesEntryPoint(string entryPoint); bool SetsSessionOption(string option); }`.
- `cs` : reprend la logique actuelle de `FrontiereClientScenarios.VerifyFields` (lecture d'un champ par classe partielle). `UsesEntryPoint(e)` est vrai si un membre du contrat portant `[NativeExport(e)]` (lu par réflexion sur `RacingGame.Host.Contract`) est appelé (`.Membre(`), ou si le symbole d'équivalence de données (table ci-dessous) apparaît.
- `cpp` : reprend `FrontiereUnrealScenarios.IsRead`/`Chain` ; `UsesEntryPoint(e)` est vrai si `RacingHostApi.cpp` résout `e` dans un champ `F` (`Resolve(F, "e")`) **et** si `F(` est appelé dans un autre fichier que `RacingHostApi.cpp` (tests compris).

## Scénarios

- « frontière : champs consommés (<client>) », un par client du registre : chaque champ feuille de `FrameView` est lu. Table `NotRead[client]`, dont chaque entrée vaut `"plan 84, prompt NN : <raison>"`.
- « frontière : couverture du contrat (<client>) » : chaque export de `rg_host.h` est utilisé (`UsesEntryPoint`), sauf s'il figure dans une catégorie fermée :
  - `PlomberieC` (tous les clients .NET en sont dispensés) : `rg_api_version`, `rg_frame_view_size`, `rg_last_error`, `rg_content_free` ;
  - `Diagnostic` (dispensé partout, utilisé par le headless et le client de référence) : `rg_diag_solver_hash`, `rg_host_copy_ffb_telemetry` si un client ne l'utilise pas ;
  - `EquivalentDonnees` (client .NET) : export → symbole du contrat lu à sa place (par exemple `rg_host_vehicle_visual` → membre de `SessionInfo`), rempli par le prompt 02 ;
  - `Derogation[client]` : export → `"plan 84, prompt NN"`. Le prompt NN retire l'entrée.
- Options de session : `OfflineStep`/`offline_step`, `ReplayCameras`/`replay_cameras`, `ReplayPath`/`replay_path` sont affectées par chaque client à autre chose qu'une constante (`SetsSessionOption`) ; même table de dérogations.
- Une entrée périmée (export utilisé, ou champ lu, alors qu'il figure dans une table) fait échouer le scénario.
- « frontière : dégâts lus par les deux clients » et « vocabulaire : deux clients » parcourent le registre au lieu de nommer les deux clients ; leurs libellés deviennent « frontière : dégâts lus par tous les clients » et « vocabulaire : tous les clients ».
