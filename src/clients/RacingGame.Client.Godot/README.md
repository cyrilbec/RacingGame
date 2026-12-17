# RacingGame.Client.Godot

Client Godot .NET : il affiche l'image de `RacingGame.Host` et transmet les entrées, sans règle, sans menu ni réglage (voir [frontière client](../../../docs/ARCHITECTURE.md#frontière-client)).

Au lancement, un écran avec barre de progression couvre le chargement ; les scènes du circuit et des voitures y sont lues en tâche de fond, sur plusieurs fils. Sans fenêtre ou sous `--script`, la partie se charge d'un bloc, prête dès `_Ready`.

## Arguments de ligne de commande

Passés après `--` (`godot --path src/clients/RacingGame.Client.Godot -- …`) :

- `--link <nom>` (ou `--link=<nom>`) : nom du tube ouvert par le launcher. Le jeu s'y connecte, et Échap ou le réglage FFB du volant met la pause dans le launcher. Sans l'argument, la partie est autonome. Le client lit l'argument (`RacingGameRoot.ReadLinkName`) et le passe à `HostOptions.LinkName` ; il n'a aucune logique de lien. Détail : [lien avec le launcher](../../RacingGame.Host/README.md#lien-avec-le-launcher).
- `--session <chemin>` : requête de session écrite par le launcher (véhicule, circuit) ; sans elle, la dernière partie.
- `--replay <fichier>` : lance un rejeu ; prioritaire sur la requête. L'hôte le vérifie (`IHostStartup.LoadSessionRequest`).
- `--replay-cams` : le rejeu utilise les caméras de rejeu gérées par l'hôte (`CameraDirector` : six plans `ReplayShotKind` : TV et ras du sol aux postes, poursuite, embarquée, hélicoptère, roue ; montage dans `ReplayEditor`) ; le client envoie sa boîte de carrosserie (`rg_host_set_body_bounds`) et lit `ReplayShot`. Sans l'option, les caméras restent celles du client.
- `--opponents id1,id2,…` (ou `--opponents=…`) : véhicules adverses, 31 au plus ; prioritaire sur la requête.
- `--quality <Bas|Moyen|Haut|Ultra>` : préréglage de rendu, à la place de celui des réglages.
- `--fx-off nom1,nom2` : coupe des effets pour un lancement (noms de `HostRenderEffect`, ex. `Ssr,Sdfgi`). Un effet est actif si son option `render.fx.*` l'est, quel que soit le préréglage, qui ne règle que l'intensité (planchers Bas/Moyen dans `RenderQualitySettings`). Sdfgi et les familles de surfaces sont désormais actifs dès Haut.

## Réglages décidés par l'hôte

Échelle, mode de mise à l'échelle, plafond d'images, résolution des rétroviseurs, cascades et distance des ombres du soleil sont lus tels que l'hôte les décide (`RenderSettingsApply.Decided`) ; le client ne porte aucun préréglage de ces valeurs. La cadence des rétroviseurs est décidée par l'hôte (`RenderScheduleState.MirrorsDue`) : `VehicleMirrors` redessine un miroir par image due et garde caméra et projection entre deux redessins. Avec `MirrorCadence` = 2 (Haut), chaque rétroviseur est redessiné 20 fois par seconde à 120 i/s ; `MirrorCadence` = 1 rend les 40 Hz. La sonde de reflet de la carrosserie est déplacée et relancée en mode `Always` sur l'image où `RenderScheduleState.ProbeDue` est vrai, puis remise en `Once` à l'image suivante (technique T0 : un déplacement seul ne relance pas toujours le rendu d'une sonde `Once`, reflet figé constaté à la recette), sans écriture de propriété ni lecture sur les autres images ; `VehicleView.ProbeState()` en compte les relances et les écritures hors image due. La preuve de rendu est `tests/godot/verify_probe_refresh.gd` (couleurs de murs dans la carrosserie).

Le réglage `MirrorShadows` est sans effet sous Godot : pas de coupure d'ombre par vue (ni `Viewport`, ni `Camera3D`, ni `Compositor` n'en portent ; les ombres sont celles de la lumière, communes à toutes les vues) ; la ligne du catalogue de rendu (`OptionCatalog.RenderRules.cs`) reste.

## Bandeau de pause

En pause dans le launcher (`HostPauseState.PausedInLauncher`), le HUD affiche « Pause — réglages dans le launcher » (`Gameplay/MinimalHud.Fault.cs`).

## Mode photo

F11 entre et sort du mode photo (touches réglables dans Commandes). Actif : 1 / 2 focale −/+, 3 / 4 ouverture −/+, 5 / 6 exposition −/+, Entrée capture, Échap sort sans autre effet. Le HUD est masqué pendant la capture. Les PNG sont enregistrés dans le dossier Images de l'utilisateur, sous-dossier `RacingGame` (`racinggame-AAAAMMJJ-HHMMSS.png`).
