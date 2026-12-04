# RacingGame.Client.Godot

Client Godot .NET : il affiche l'image de `RacingGame.Host` et transmet les entrées, sans règle, sans menu ni réglage (voir [frontière client](../../../docs/ARCHITECTURE.md#frontière-client)).

## Arguments de ligne de commande

Passés après `--` (`godot --path src/clients/RacingGame.Client.Godot -- …`) :

- `--link <nom>` (ou `--link=<nom>`) : nom du tube ouvert par le launcher. Le jeu s'y connecte, et Échap ou le réglage FFB du volant met la pause dans le launcher. Sans l'argument, la partie est autonome. Le client lit l'argument (`RacingGameRoot.ReadLinkName`) et le passe à `HostOptions.LinkName` ; il n'a aucune logique de lien. Détail : [lien avec le launcher](../../RacingGame.Host/README.md#lien-avec-le-launcher).
- `--session <chemin>` : requête de session écrite par le launcher (véhicule, circuit) ; sans elle, la dernière partie.
- `--replay <fichier>` : lance un rejeu ; prioritaire sur la requête.
- `--opponents id1,id2,…` (ou `--opponents=…`) : véhicules adverses, 31 au plus ; prioritaire sur la requête.
- `--quality <Bas|Moyen|Haut|Ultra>` : préréglage de rendu, à la place de celui des réglages.

## Bandeau de pause

En pause dans le launcher (`HostPauseState.PausedInLauncher`), le HUD affiche « Pause — réglages dans le launcher » (`Gameplay/MinimalHud.Fault.cs`).
