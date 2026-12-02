# Contrat — requête de session, dossiers et lancement

Lu par les prompts 01, 02, 03, 05, 09, 10, 11. Fichiers : `src/RacingGame.Host/Session/*.cs`. Noms de l'hôte recalés le 2026-12-02 (plan 22 mergé).

## Dossiers (`HostPaths`, prompt 03)

```csharp
public static class HostPaths
{   public const string UserDataVariable = "RACINGGAME_USERDATA", ContentVariable = "RACINGGAME_CONTENT";
    public static string UserDataDirectory();   // variable, sinon %APPDATA%\RacingGame ; créé si absent
    public static string? ResolveContentRoot(string? explicitRoot);
    // explicitRoot, sinon variable, sinon <AppContext.BaseDirectory>/content s'il contient vehicles/, sinon null
}
public static class UserDataMigration
{   public static int CopyMissing(string legacyDirectory, string userDataDirectory); }
```

- `CopyMissing` copie les fichiers de la liste relevée au prompt 01 (JSON des magasins, `controls/`, rejeux) absents de la cible ; n'écrase jamais ; rend le nombre de fichiers copiés ; dossier source absent → 0.
- Godot : dossier utilisateur = `HostPaths.UserDataDirectory()`, porté par `HostContent.UserDataDirectory` (aujourd'hui `LegacySettingsImporter.SettingsDirectory` = `user://`) ; au démarrage, `CopyMissing(user://, …)` puis l'import des `.cfg` existant (`LegacySettingsImporter.Run`, scénario « frontend : réglages » vert). Racine de contenu : éditeur → `ProjectSettings.GlobalizePath("res://")` ; exporté → `<dossier de l'exécutable>/content`. Les données passent par `DirectoryHostContent(root, userDataDirectory)` ; le visuel (`.tscn`, `.glb`, `assets/`) reste en `res://`.
- Données (hors `.pck` à l'export) : `vehicles/*/vehicle.json`, `vehicles/*/audio/*`, paquets de spéciale `stages/<id>/*.json` et `stages/<id>/*.bin` (`stage.json`, `route.json`, `obstacles.json`, `attribution.json`, `rubber.bin`, `terrain.bin`, `water.bin`).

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

`<UserData>/session.lock`, `FileShare.None`, `FileOptions.DeleteOnClose`. Pris par `OptionCatalog.Open(…, owner: true)` (le jeu, dès le menu de départ), libéré à la fermeture du processus. Le launcher ne le prend jamais ; il teste `IsHeld` avant chaque écriture et chaque seconde.

## Lancement (`EngineLaunch`, prompt 05)

```csharp
public sealed record EngineLaunchSettings(string ExecutablePath, string Arguments, string ContentDirectory);
public static class EngineLaunch
{   public static (string FileName, string Arguments) Build(EngineLaunchSettings s, string sessionPath);
    public static string? FindRepositoryRoot(string startDirectory); }   // remonte jusqu'à RacingGame.sln
```

- `Arguments` porte `{session}` et `{content}`, remplacés par les chemins entre guillemets (guillemets internes refusés : `ArgumentException`).
- Défaut de développement (dans le launcher, pas dans Host) : `<racine>/Godot_exe/Godot_v4.7.2-stable_mono_win64_console.exe`, `--path "<racine>/src/RacingGame.Client" -- --session {session}`, contenu `<racine>/src/RacingGame.Client`.

## Scénarios (préfixe « options : »)

| Nom | Prompt | Vérifie |
|---|---|---|
| `dossier utilisateur` | 03 | variable respectée ; `CopyMissing` copie l'absent, n'écrase pas, source absente → 0 |
| `contenu hors moteur` | 03 | `DirectoryHostContent` sur le dossier du client liste les mêmes véhicules et spéciales que le contenu actuel |
| `requête de session` | 05 | aller-retour JSON exact ; `ApplyTo` = valeurs de référence relevées (menu actuel, défauts) ; version 2 refusée |
| `verrou de partie` | 05 | `TryAcquire` puis second `TryAcquire` null, `IsHeld` vrai ; après `Dispose`, faux |
| `lancement moteur` | 05 | substitution avec espaces dans les chemins ; guillemet interne refusé ; racine trouvée depuis un sous-dossier |
