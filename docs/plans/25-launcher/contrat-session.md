# Contrat — requête de session, dossiers et lancement

Lu par les prompts 01, 02, 03, 05, 09, 10, 11, 15, 18. Fichiers : `src/RacingGame.Host/Session/*.cs`. Noms de l'hôte recalés le 2026-12-03 (`HostContent.UserDataDirectory` ~17, `DirectoryHostContent(root, userDataDirectory, engine)` ~55, `HostEngine` ~7, `HostOptions` ~53, `Opponents` ~67).

## Dossiers (`HostPaths`, prompt 03)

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
- `CopyMissing` copie les fichiers de la liste relevée au prompt 01 (JSON des magasins, `controls/`, rejeux) absents de la cible ; n'écrase jamais ; rend le nombre de fichiers copiés ; dossier source absent → 0.
- Godot : dossier utilisateur = `HostPaths.UserDataDirectory(HostEngine.Godot)`, porté par `HostContent.UserDataDirectory` (aujourd'hui `LegacySettingsImporter.SettingsDirectory` ~32 = `user://`, aussi lu par `ControlsHost` ~60) ; au démarrage, `CopyMissing(user://, …)` puis l'import des `.cfg` existant (`LegacySettingsImporter.Run` ~42, dont `render_quality.cfg` vers `render-settings.json` ; scénario « frontend : réglages » vert).
- Unreal : dossier `HostPaths.UserDataDirectory(HostEngine.Unreal)`, choisi par l'hôte natif quand `user_data_dir` est NULL (contrat-natif.md) ; `Saved/RacingHost` n'est pas migré. Racine de contenu : éditeur → `ProjectSettings.GlobalizePath("res://")` ; exporté → `<dossier de l'exécutable>/content`. Les données passent par `DirectoryHostContent(root, userDataDirectory)` ; le visuel (`.tscn`, `.glb`, `assets/`) reste en `res://`.
- Données (hors `.pck` à l'export) : `vehicles/*/vehicle.json`, `vehicles/*/audio/*`, paquets de spéciale `stages/<id>/*.json` et `stages/<id>/*.bin` (spéciales `imola_2024`, `sebring` : `stage.json`, `route.json`, `obstacles.json`, `attribution.json`, `road_materials.json`, `materials_look.json`, `materials.json` s'il existe, `rubber.bin`, `terrain.bin`, `water.bin`, `far_height.bin`). Le visuel (`.glb`, `model.tscn`, `ao.res`, `stages/<id>/materials/`, `assets/`) reste dans le paquet du moteur.

## Requête (`SessionRequest`, prompt 05)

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
- Ligne de commande : `--session <chemin>` dans les arguments utilisateur (Godot : après `--`). Présent : le client démarre la spéciale sans menu ; en course, le bouton « Retour au menu » devient « Quitter ». `--replay` reste prioritaire ; `--opponents` (`RacingGameRoot.ReadOpponentIds`), s'il est donné, remplace `Opponents` de la requête.

## Verrou (`UserDataLock`, prompt 05)

```csharp
public sealed class UserDataLock : IDisposable
{   public static UserDataLock? TryAcquire(string userDataDirectory);   // null si déjà tenu
    public static bool IsHeld(string userDataDirectory); }
```

`<UserData>/session.lock`, `FileShare.None`, `FileOptions.DeleteOnClose`. `<UserData>` = dossier du moteur. Pris par `OptionCatalog.Open(…, owner: true)` dans Godot (dès le menu de départ) et par l'hôte natif à `rg_host_create` dans Unreal (contrat-natif.md) ; libéré à la fermeture du processus. Le launcher ne le prend jamais ; il teste `IsHeld` sur le dossier du moteur choisi avant chaque écriture et chaque seconde. Godot et Unreal tiennent chacun le leur en même temps.

## Lancement (`EngineLaunch`, prompt 05)

```csharp
public sealed record EngineLaunchSettings(HostEngine Engine, string ExecutablePath, string Arguments, string ContentDirectory);
public static class EngineLaunch
{   public static (string FileName, string Arguments) Build(EngineLaunchSettings s, string sessionPath);
    public static string? FindRepositoryRoot(string startDirectory); }   // remonte jusqu'à RacingGame.sln
```

- `Arguments` porte `{session}` et `{content}`, remplacés par les chemins entre guillemets (guillemets internes refusés : `ArgumentException`).
- Défauts de développement (dans le launcher, pas dans Host) :
  - Godot : `<racine>/Godot_exe/Godot_v4.7.2-stable_mono_win64_console.exe`, `--path "<racine>/src/RacingGame.Client" -- --session {session}`, contenu `<racine>/src/RacingGame.Client`.
  - Unreal : `<UE>/Engine/Binaries/Win64/UnrealEditor.exe`, `"<racine>/src/RacingGame.Unreal/RacingGame.uproject" -game -session={session}`, contenu `<racine>/src/RacingGame.Client`. `<UE>` : mêmes règles que `tools/unreal/find-unreal.ps1` (`RACINGGAME_UNREAL`, sinon `UE_5.*` le plus récent ≥ 5.5 sous `%ProgramFiles%\Epic Games` puis `%USERPROFILE%\Epic Games`) ; introuvable → chemin vide.
- La requête est écrite dans le dossier du moteur lancé : `<UserData du moteur>/session-request.json`.

## Scénarios (préfixe « options : »)

| Nom | Prompt | Vérifie |
|---|---|---|
| `dossier utilisateur` | 03 | variable respectée ; `UserDataDirectory(Godot)` ≠ `UserDataDirectory(Unreal)`, tous deux sous `UserDataRoot` ; `CopyMissing` copie l'absent, n'écrase pas, source absente → 0 |
| `contenu hors moteur` | 03 | `DirectoryHostContent` sur le dossier du client liste les mêmes véhicules et spéciales que le contenu actuel |
| `requête de session` | 05 | aller-retour JSON exact ; `ApplyTo` = valeurs de référence relevées (menu actuel, défauts) ; version 2 refusée |
| `verrou de partie` | 05 | `TryAcquire` puis second `TryAcquire` null, `IsHeld` vrai ; après `Dispose`, faux ; verrou Godot tenu, `TryAcquire` du dossier Unreal réussit |
| `lancement moteur` | 05 | substitution avec espaces dans les chemins ; guillemet interne refusé ; racine trouvée depuis un sous-dossier ; `{session}` collé à un préfixe (`-session={session}` → `-session="…"`) |
