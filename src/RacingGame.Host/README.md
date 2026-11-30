# RacingGame.Host

## Rôle

Façade du moteur pour un client : composition et cycle de vie (`GameHost` : Create, Compose, Start, Tick, Dispose) et image de sortie (`FrameView`) sous forme de structures simples, sans type Godot. Le client Godot ne fait que lire `FrameView` et appliquer les actions via `GameHost.SendAction`.

## Types publics principaux

- `GameHost` : point d'entrée de la composition et de la boucle.
- `HostOptions` : options de lancement (dont `--replay`).
- `HostAction` : actions envoyées par le client (identifiants stables).
- `ControlsService` : service de commandes partagé (écran des commandes, panneau FFB).
- `ReplayDirector` : rejeu depuis le menu et par ligne de commande.
- `FrameView`, `HostBuffers`, `FrameViewBuilder` : disposition de l'image et son remplissage.
- `SessionInfo`, `SessionInfoBuilder`, `GameHost.Info` : données de chargement du client (véhicule : dynamique, pose de départ, dégâts, section visuelle), lues une fois après `Compose`.

## Règle de dépendance

- Dépend de `RacingGame.Frontend` et du cœur physique ; ne référence ni Godot ni le client.
- Compatible AOT (`IsAotCompatible`), comme `RacingGame.Frontend`.
- Le client (`RacingGame.Client`) dépend de cette façade, jamais l'inverse.

## Voir aussi

- [Guide de portage moteur](../../docs/portage-moteur.md) : contrat de `FrameView` et cibles Unreal et Unity.
- [RacingGame.Frontend](../RacingGame.Frontend/README.md) : logique pure consommée par l'hôte.
