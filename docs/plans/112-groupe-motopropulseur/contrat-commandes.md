# Contrat — Commandes et sorties

Lu par les prompts 05, 06 et 08.

## Entrées (`DriverInputs`)

| Champ | Type | Défaut | Sens |
| --- | --- | --- | --- |
| `PushToPass` | bool | false | Bouton, lu sur front montant |
| `HybridDeploy` | bool | false | Maintenu |
| `HybridRegen` | float 0–1 | 0 | Palette, analogique ou tout-ou-rien |

Les valeurs par défaut laissent le solveur au bit près. Les rejeux enregistrés avant ce plan se relisent avec ces trois champs à leur défaut (`docs/replay.md`). Une voiture sans bloc ignore ces entrées.

## Sorties

| Grandeur | Unité | Source |
| --- | --- | --- |
| Quota de push-to-pass restant | s | `R` (contrat moteur) |
| Push-to-pass actif, délai restant | bool, s | `actif`, `cd` |
| Énergie stockée, fraction | kJ, 0–1 | `E`, `E/E_max` |
| Puissance du moteur électrique | kW, signée | `T_mgu·ω/1000` |

Elles passent par `PhysicsTelemetry`, le contrat de frontière client (membres publics conformes à `RG1003`, parité de l’API C et des en-têtes générés) et `DashboardSignals`. Le HUD de Godot affiche le quota et la charge. La lecture par Unreal suit `docs/contrat-client.md`. Le son et l’affichage lisent ces sorties sans retour sur le solveur.

## Commandes physiques

Liaisons par défaut pour volant et clavier dans `RacingGame.Controls` (bouton de push-to-pass, bouton de déploiement, palette de récupération), configurables comme les autres actions du launcher.
