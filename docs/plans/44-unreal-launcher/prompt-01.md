# Prompt 01 — Scénarios « natif : » de l'API 2 et surfaces vides

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-natif.md](contrat-natif.md).

- Objectif et périmètre : tests d'abord. Aucune fonctionnalité : les scénarios échouent tant que le code manque. Préalable à vérifier d'abord : `src/RacingGame.Host/Link/` et `HostOptions.LinkName` existent (plans 25 et 43 fusionnés) ; sinon `Bloqué (information manquante : plans 25 et 43 non fusionnés)`.
  - Surfaces : les quatre exports nouveaux dans `Exports.cs` (corps : erreur `RG_E_INTERNAL` « non implémenté »), `RgHostOptions` et `NativeHostOptions` avec `owns_user_data`, `session_path`, `link_name` (lus, pas encore utilisés), `EngineLaunch.FindUnrealEditor()` et sa surcharge interne (`throw new NotImplementedException()`). `RG_API_VERSION` reste 1 et `rg_host.h` n'est pas modifié (prompt 02).
  - Écrire dans `src/RacingGame.Physics.Headless/NativeHostScenarios.cs` (scindé en `NativeHostScenarios.Api2.cs` au-delà de 400 lignes) les scénarios du tableau du contrat : `requête de session`, `dossier et verrou`, `lien`, `souris et affichage`, `constantes`, `positions physiques` ; mettre à jour `natif : API C` (version 2, taille 88 refusée, 17 exports) ; `options : moteur Unreal` dans `OptionsScenarios.cs` ; tous enregistrés dans `Program.cs`.
  - Mécanique : exports appelés par pointeurs de fonctions (modèle : `VerifyApi`) ; dossiers temporaires par `RACINGGAME_USERDATA` ; requête écrite par `SessionRequest.Save` avec un véhicule et un circuit autres que les défauts du catalogue (ceux d'« options : requête de session ») ; `lien` : `LauncherLink` du même processus (modèle : `LinkScenarios.cs`) ; `constantes` et `positions physiques` lisent les en-têtes comme des textes (modèle : `VerifyHeader`) ; `moteur Unreal` : arborescences factices `UE_5.4`, `UE_5.6`, `UE_5.8` dans un dossier temporaire.
  - `tools/rg-only-map.txt` : `tools/native/bench/rg_win_keys.h` et `src/RacingGame.Host.Native/include/**` → `natif :`.
- Fichiers de départ : `src/RacingGame.Physics.Headless/NativeHostScenarios.cs` (`VerifyApi`, `VerifyKeys`, `VerifyHeader`), `LinkScenarios.cs`, `OptionsScenarios.cs`, `Program.cs` (~326-331), `src/RacingGame.Host.Native/Exports.cs`, `RgHostOptions.cs`, `NativeHostOptions.cs`, `src/RacingGame.Host/Session/EngineLaunch.cs`, `HostKeys.cs`, `tools/rg-only-map.txt`.
- Scénarios d'itération : `RG_ONLY=natif :|options : moteur|architecture`.
- Critère de sortie : build vert ; scénarios nouveaux ou mis à jour rouges par leur attendu seulement (aucune exception de mécanique) ; « natif : composition », « informations de session », « en-tête à jour », « empreinte du solveur » verts.
