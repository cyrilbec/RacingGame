# RacingGame.Host

## Rôle

Façade du moteur pour un client : composition et cycle de vie (`GameHost` : Create, Compose, Start, Tick, Dispose) et données de sortie sous forme de structures simples, sans type Godot. Le client Godot ne fait que lire ces données et envoyer ses entrées (`HostCommands`, `GameHost.SendAction`).

## Surfaces client

Trois surfaces, toutes dans `RacingGame.Host` ; la règle complète est dans [docs/ARCHITECTURE.md](../../docs/ARCHITECTURE.md#règles) (« Frontière client »).

| Surface | Sens | Quand | Types |
|---|---|---|---|
| Image | hôte → client | chaque image | `FrameView`, `HostBuffers` |
| Chargement | hôte → client | une fois, après `Start` | `SessionInfo` |
| Entrées | client → hôte ; hôte → client | à la demande | `HostCommands`, `HostEvents`, `HostSettings` (`HostControls` : plan 23) |

Aucun type de `Physics`, `Session`, `Frontend`, `Controls`, `ForceFeedback` ou `Audio` dans une signature publique, sauf `ControlsService` et `GameHost.Controls` jusqu'au plan 23 (scénario « frontière : surface de l'hôte »).

## Ajouter un champ à FrameView

1. Ajouter le champ à la structure, l'écrire dans `FrameViewBuilder` ou le publisher concerné (`*Publisher`).
2. Incrémenter `FrameView.CurrentVersion` si la disposition change, et mettre à jour le contrat du plan ([contrat-frameview](../../docs/plans/22-frameview-unique/contrat-frameview.md)).
3. Lire le champ dans un fichier du client, par `FrameView` seulement.
4. Le scénario « frontière : champs consommés » échoue si un champ n'est jamais écrit (≠ 0 dans la session du client factice) ou jamais lu par le client ; les exceptions sont listées dans le contrat.

## Types publics principaux

- `GameHost` : point d'entrée de la composition et de la boucle.
- `HostOptions` : options de lancement (dont `--replay` et `Opponents`, 31 véhicules adverses au plus, sans effet pendant un rejeu ; l'hôte câble l'IA : un `AiDriver` par adversaire, créé une fois à la composition, à partir de la capacité de conduite fournie par `OpponentCapability` ; sans elle ni fabrique explicite, les adversaires restent immobiles). `RacingGame.Host` référence `RacingGame.AI` ; `Session` ne le référence pas.
- `FrameView.Opponents` / `OpponentCount` (version 4) et `SessionInfo.Opponents` : adversaires interpolés au même retard que le joueur, rotation des roues intégrée par l'hôte.
- `HostAction` : actions envoyées par le client (identifiants stables).
- `ControlsService` : service de commandes partagé (écran des commandes, panneau FFB).
- `ReplayDirector` : rejeu depuis le menu et par ligne de commande.
- `FrameView`, `HostBuffers`, `FrameViewBuilder` : disposition de l'image et son remplissage.
- `HealthView` (`FrameView.Health`) : arrêt de la simulation sur une `SimulationFaultException` (`Faulted`, `FaultTick`), relu à chaque image.
- `HostEventKind.SimulationFault` (`HostEvents`) : événement émis au passage en défaut, avec le message ; le client affiche le bandeau de défaut.
- `SessionInfo`, `SessionInfoBuilder`, `GameHost.Info` : données de chargement du client (véhicule : dynamique, pose de départ, dégâts, section visuelle), lues une fois après `Compose`.

## Règle de dépendance

- Les références de projet sont celles de la table « Modules » de [docs/ARCHITECTURE.md](../../docs/ARCHITECTURE.md#modules), vérifiées par le scénario « architecture ». Ne référence ni Godot ni le client.
- Compatible AOT (`IsAotCompatible`), comme `RacingGame.Frontend`.
- Le client (`RacingGame.Client`) dépend de cette façade, jamais l'inverse.

## Voir aussi

- [Guide de portage moteur](../../docs/portage-moteur.md) : contrat de `FrameView` et cibles Unreal et Unity.
- [RacingGame.Frontend](../RacingGame.Frontend/README.md) : logique pure consommée par l'hôte.
