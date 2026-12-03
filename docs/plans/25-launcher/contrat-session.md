# Contrat — requête de session, dossiers et lancement

Lu par les prompts 02, 03, 05, 07, 13, 16, 19, 21, 23, 26. Fichiers : `src/RacingGame.Host/Session/*.cs`. Noms de l'hôte recalés le 2026-12-03 (`HostContent.UserDataDirectory` ~17, `DirectoryHostContent(root, userDataDirectory, engine)` ~55, `HostEngine` ~7, `HostOptions` ~53, `Opponents` ~67).

## Dossiers (`HostPaths`, prompt 05)

```csharp
public static class HostPaths
{   public const string UserDataVariable = "RACINGGAME_USERDATA", ContentVariable = "RACINGGAME_CONTENT";
    public static string UserDataRoot();                          // variable, sinon %APPDATA%\RacingGame
    public static string UserDataDirectory(HostEngine engine);    // <UserDataRoot>\<godot|unreal|unity> (nom en minuscules) ; créé si absent
    public static string? ResolveContentRoot(string? explicitRoot);
    // explicitRoot, sinon variable, sinon <AppContext.BaseDirectory>/content s'il contient vehicles/, sinon null
}
public static class UserDataMigration
{   public static int CopyMissing(string legacyDirectory, string userDataDirectory); }
```

- Un dossier par moteur : Godot et Unreal tournent en même temps sans écrire le même fichier ; chaque dossier a son verrou. Rien n'est écrit à la racine.
- `CopyMissing` copie les fichiers de la liste relevée au prompt 02 (JSON des magasins, `controls/`, rejeux) absents de la cible ; n'écrase jamais ; rend le nombre de fichiers copiés ; dossier source absent → 0.
- Godot : dossier utilisateur = `HostPaths.UserDataDirectory(HostEngine.Godot)`, porté par `HostContent.UserDataDirectory` (aujourd'hui `LegacySettingsImporter.SettingsDirectory` ~32 = `user://`, aussi lu par `ControlsHost` ~60) ; au démarrage, `CopyMissing(user://, …)` puis l'import des `.cfg` existant (`LegacySettingsImporter.Run` ~42, dont `render_quality.cfg` vers `render-settings.json` ; scénario « frontend : réglages » vert).
- Unreal : dossier `HostPaths.UserDataDirectory(HostEngine.Unreal)`, choisi par l'hôte natif quand `user_data_dir` est NULL (contrat-natif.md) ; `Saved/RacingHost` n'est pas migré. Racine de contenu : éditeur → `ProjectSettings.GlobalizePath("res://")` ; exporté → `<dossier de l'exécutable>/content`. Les données passent par `DirectoryHostContent(root, userDataDirectory)` ; le visuel (`.tscn`, `.glb`, `assets/`) reste en `res://`.
- Données (hors `.pck` à l'export) : `vehicles/*/vehicle.json`, `vehicles/*/audio/*`, paquets de spéciale `stages/<id>/*.json` et `stages/<id>/*.bin` (spéciales `imola_2024`, `sebring` : `stage.json`, `route.json`, `obstacles.json`, `attribution.json`, `road_materials.json`, `materials_look.json`, `materials.json` s'il existe, `rubber.bin`, `terrain.bin`, `water.bin`, `far_height.bin`). Le visuel (`.glb`, `model.tscn`, `ao.res`, `stages/<id>/materials/`, `assets/`) reste dans le paquet du moteur.

## Requête (`SessionRequest`, prompt 07)

```csharp
public sealed record SessionRequest
{   public int Version { get; init; } = 1;
    public required string VehicleId { get; init; }
    public required string StageId { get; init; }
    public string? ReplayPath { get; init; }
    public float? FuelLoadKg { get; init; }           // null : défaut du véhicule (types de HostOptions)
    public float? DriverMassKg { get; init; }         // null : défaut du véhicule
    public float RubberLevel { get; init; }           // 0 à 1
    public IReadOnlyList<string> Opponents { get; init; } = [];   // ids de véhicules, FrameView.MaxOpponents au plus
    public required HostConditions Conditions { get; init; }      // jumelle de ReplayConditions
    public static SessionRequest Load(string path);   // version supérieure → InvalidDataException
    public void Save(string path);                    // AtomicJsonFile, contexte JSON source-generated de Host
    public HostOptions ApplyTo(HostOptions options);  // with { VehicleId, StageId, ReplayPath, FuelLoadKg, DriverMassKg, RubberLevel, Opponents, Conditions }
    public static bool TryFromCommandLine(IReadOnlyList<string> args, out string? path); }
```

- Fichier : `<UserData>/session-request.json`, écrit par `OptionCatalog` à chaque `Set` d'une option `session.*` ou `weather.*` (les magasins météo et gomme restent écrits).
- Ligne de commande : `--session <chemin>` dans les arguments utilisateur (Godot : après `--` ; Unreal : `-session=<chemin>`). Présent : le jeu démarre cette requête. Absent (jeu lancé seul : F5, essai) : le jeu démarre la dernière partie, `OptionCatalog.Open(content, owner: true).BuildRequest()` sur son dossier (défauts du catalogue si `session-request.json` manque). Aucun menu dans aucun cas. `--replay` reste prioritaire ; `--opponents` (`RacingGameRoot.ReadOpponentIds`), s'il est donné, remplace `Opponents` de la requête.
- `--link <nom>` (Unreal : `-link=<nom>`) : nom du tube du launcher (contrat-lien.md) ; absent : mode autonome.

## Verrou (`UserDataLock`, prompt 07)

```csharp
public sealed class UserDataLock : IDisposable
{   public static UserDataLock? TryAcquire(string userDataDirectory);   // null si déjà tenu
    public static bool IsHeld(string userDataDirectory); }
```

`<UserData>/session.lock`, `FileShare.None`, `FileOptions.DeleteOnClose` ; `<UserData>` = dossier du moteur. Un seul écrivain des réglages à la fois, **celui qui a la main** :
- le jeu le prend au démarrage (`OptionCatalog.Open(…, owner: true)` dans Godot ; `rg_host_create` dans l'hôte natif) et le garde tant qu'il a la main ;
- à la pause liée au launcher, le jeu fait `ReleaseOwnership()` (catalogue et `HostControls` vidés sur disque) **avant** d'envoyer `paused` ; le launcher fait `TryTakeOwnership()` (nouvel essai toutes les 50 ms pendant 2 s, puis message d'erreur) ;
- à « Reprendre », le launcher fait `ReleaseOwnership()` **avant** d'envoyer `resume` ; le jeu fait `TryTakeOwnership()` (mêmes essais), puis `Reload` ;
- hors pause, le launcher ne prend jamais le verrou : il teste `IsHeld` pour griser l'affichage. Le système libère le verrou à la mort du processus qui le tient.

## Lancement (`EngineLaunch`, prompt 07)

```csharp
public sealed record EngineLaunchSettings(HostEngine Engine, string ExecutablePath, string Arguments, string ContentDirectory);
public static class EngineLaunch
{   public static (string FileName, string Arguments) Build(EngineLaunchSettings s, string sessionPath, string linkName);
    public static string? FindRepositoryRoot(string startDirectory); }   // remonte jusqu'à RacingGame.sln
```

- `Arguments` porte `{session}`, `{content}` et `{link}`, remplacés par les valeurs entre guillemets (guillemets internes refusés : `ArgumentException`).
- Défauts de développement (dans le launcher, pas dans Host) :
  - Godot : `<racine>/Godot_exe/Godot_v4.7.2-stable_mono_win64_console.exe`, `--path "<racine>/src/RacingGame.Client" -- --session {session} --link {link}`, contenu `<racine>/src/RacingGame.Client`.
  - Unreal : `<UE>/Engine/Binaries/Win64/UnrealEditor.exe`, `"<racine>/src/RacingGame.Unreal/RacingGame.uproject" -game -session={session} -link={link}`, contenu `<racine>/src/RacingGame.Client`. `<UE>` : mêmes règles que `tools/unreal/find-unreal.ps1` (`RACINGGAME_UNREAL`, sinon `UE_5.*` le plus récent ≥ 5.5 sous `%ProgramFiles%\Epic Games` puis `%USERPROFILE%\Epic Games`) ; introuvable → chemin vide.
- La requête est écrite dans le dossier du moteur lancé : `<UserData du moteur>/session-request.json`.
- Chemins `src/RacingGame.Client` et `src/RacingGame.Unreal` : ceux d'avant le rangement ; les prompts 23 et 24 les remplacent (contrat-rangement.md).

## Scénarios (préfixe « options : »)

| Nom | Vert au prompt | Vérifie |
|---|---|---|
| `dossier utilisateur` | 05 | variable respectée ; `UserDataDirectory(Godot)` ≠ `UserDataDirectory(Unreal)`, tous deux sous `UserDataRoot` ; `CopyMissing` copie l'absent, n'écrase pas, source absente → 0 |
| `contenu hors moteur` | 05 | `DirectoryHostContent` sur le dossier du client liste les mêmes véhicules et spéciales que le contenu actuel |
| `requête de session` | 07 | aller-retour JSON exact ; `ApplyTo` = valeurs de référence relevées (menu actuel, défauts) ; version 2 refusée |
| `verrou de partie` | 07 | `TryAcquire` puis second `TryAcquire` null, `IsHeld` vrai ; après `Dispose`, faux ; verrou Godot tenu, `TryAcquire` du dossier Unreal réussit |
| `verrou passé` | 07 | catalogue A propriétaire, B non : `Set` de B → `ReadOnly` ; `A.ReleaseOwnership()`, `B.TryTakeOwnership()` vrai, `Set` de B écrit ; `B.ReleaseOwnership()`, `A.TryTakeOwnership()` vrai et A relit la valeur de B |
| `lancement moteur` | 07 | substitution de `{session}`, `{content}`, `{link}` avec espaces dans les chemins ; guillemet interne refusé ; racine trouvée depuis un sous-dossier ; `{session}` collé à un préfixe (`-session={session}` → `-session="…"`) |
