# Prompt 02 — API C version 2 : requête, verrou, lien, souris, affichage

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-natif.md](contrat-natif.md).

- Objectif et périmètre : section « `rg_host.h` (version 2) » du contrat. Rien des touches (prompt 03) ni du client Unreal (prompt 04), qui ne compile plus contre cet en-tête jusqu'au prompt 04 : c'est attendu.
  - `rg_host.h` : version 2, structure de 104 octets, quatre exports, constantes ; commentaires à jour (`user_data_dir`, `vehicle_id`).
  - `NativeHost.Create` : `HostOptions` seulement : dossier (`HostPaths.UserDataDirectory(engine)` si NULL), choix de la partie dans l'ordre du contrat, `OwnsUserData`, `LinkName`. Aucune règle propre : `SessionRequest`, verrou et lien sont ceux de `Host`. Le dossier de Godot codé en dur (~25-26) disparaît.
  - `rg_session_resolve` : même choix de partie, sans `GameHost` ; factoriser le choix dans une méthode interne de `NativeHost` appelée par les deux chemins.
  - `Exports.cs` : exports nouveaux, erreurs par `ExportErrors` (modèle des exports voisins) ; `InvalidOperationException` du verrou → `RG_E_STATE` ; `FileNotFoundException`, `InvalidDataException` → `RG_E_DATA`.
  - `tools/native/publish-host.ps1` (~7-11) : liste des 17 exports ; `tools/native/bench` : `struct_size` et version mis à jour pour qu'il compile.
  - Résultat attendu : un client natif démarre la partie préparée par le launcher, sur le dossier de son moteur, lié au launcher.
  - Comportements touchés : création de l'hôte natif (essais et banc par identifiants : inchangés), dossier par défaut.
- Fichiers de départ : `src/RacingGame.Host.Native/include/rg_host.h`, `Exports.cs`, `ExportErrors.cs`, `NativeHost.cs` (~22-59), `NativeHostOptions.cs`, `RgHostOptions.cs`, `src/RacingGame.Host/Session/SessionRequest.cs`, `HostPaths.cs`, `HostSettings.cs` (`RenderQuality`, `DisplayMode`), `GameHost.cs` (`NotifyPointer`), `tools/native/publish-host.ps1`, `tools/native/bench/` (grep `struct_size`).
- Scénarios : valeurs et seuils intouchables (attendu faux = `Bloqué (échec : …)`) ; mécanique corrigeable (règle commune).
- Scénarios d'itération : `RG_ONLY=natif :|lien :|architecture` ; fin de prompt : mêmes scénarios, `./tools/native/publish-host.ps1`, `./tools/native/run-bench.ps1`.
- Critère de sortie : scénarios « natif : » verts sauf `positions physiques` ; publication et banc verts ; empreinte du solveur inchangée.
