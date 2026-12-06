# Contrat — manques mesurés

Lu par les prompts 07 et 08. Écrit au prompt 06 : les trois sections sont remplacées par la liste exhaustive du rapport du client de référence (une ligne par besoin `absent` ou `manque`), avec le lot de chaque ligne (au plus 8 manques par lot ; 07 d'abord). Aucune ligne : la section reste vide et le prompt du lot est `Fait` sans changement.

## À combler (lots 07 et 08)

Mesure au prompt 06 : aucune partie n'a été lancée (consigne de vitesse de la campagne) ; la liste vient des besoins déclarés `manque` à l'inventaire (prompt 01) et de la lecture du code. Les besoins `absent` que la partie révélerait ne sont pas connus : à ajouter ici dès qu'un rapport existe.

| Besoin (`id`) | Donnée manquante | Forme (vue, description, visuel, session) | Structure et fichier d'écriture | Lot |
|---|---|---|---|---|
| `rejeu.fichier` | chemin du rejeu enregistré de la partie (`<données utilisateur>/replays/last.rgreplay`, copie du dernier essai ; écrit à l'arrêt de l'hôte, essai de 30 s simulées au moins) | `rg_session_info` : champ `last_replay_path` (chaîne UTF-8, fin de structure) | `SessionInfo` et `SessionInfoBuilder` (`src/RacingGame.Host/SessionInfoBuilder.cs`), `SessionInfoBlock` (`src/RacingGame.Host.Native/SessionInfoBlock.cs`), `rg_host.h` | 07 |

## Question ouverte pour l'utilisateur (export nouveau, règle à déplacer, choix de contrat)

| Besoin (`id`) | Pourquoi aucun champ ne suffit | Option proposée |
|---|---|---|
| (aucun) | | |

## Propre au moteur ou couvert par un autre plan (aucun comblement)

| Besoin (`id`) | Raison (`[modele]`, `[materiel]`, `[audio]`, plan 74 ou 75) |
|---|---|
| `piste.aspect-materiaux` | plan 74 (aspect des matériaux sans `materials_look.json`) |
| `meteo.ciel` | plan 74 (environnement et ciel lus dans `materials_look.json`) |
| `degats.adversaires` | plan 75 (dégâts des adversaires dans la vue) |
| relief lointain (`far_height.bin`) | `[modele]` : cuit par le client à partir de ses propres maillages (`FarHeightBaker`), donnée dérivée du moteur ; besoin retiré |
| bibliothèque de végétation (`assets.json`, `species.json`) | `[modele]` : réglages liés aux modèles 3D que chaque moteur charge ; besoin retiré |
