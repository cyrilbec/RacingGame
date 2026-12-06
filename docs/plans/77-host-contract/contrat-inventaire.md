# Contrat — inventaire mesuré et découpage

Lu par les prompts 02 à 14. Écrit au prompt 01 : les sections ci-dessous sont remplacées par la liste exhaustive mesurée. Un prompt suivant ajoute une ligne de décision, ne renomme pas une entrée.

## Types publics de `RacingGame.Host`

Une ligne par type public (244 mesurés à la rédaction, 142 lus par le client Godot, 37 par l'adaptateur natif).

| Type | Famille | Lu par (Godot : fichiers ; Native : fichiers ; Launcher : nombre) | Devenir | Prompt |
|---|---|---|---|---|
| (écrit au prompt 01) | | | | |

Familles : `vue`, `commande`, `réglage`, `option`, `profil`, `rejeu`, `session`, `contenu`, `présentation`, `autre`. Devenir : `D` donnée déplacée dans le contrat ; `I` interface du contrat (nom) ; `S` service de présentation derrière `IPresentationServices` ; `H` reste dans l'hôte (composition seulement, plus aucun client n'en a besoin). Prompt : 03 à 08 pour le contrat, 10 à 12 pour Godot, 14 pour l'adaptateur.

## Membres appelés sur l'hôte

Une ligne par membre de `GameHost`, `HostSettings` (statiques compris) et statique d'un type de `Host` appelé par Godot ou l'adaptateur : membre, appelants (fichier:ligne), fréquence (`image`, `chargement`, `une fois`), interface cible.

| Membre | Appelants | Fréquence | Interface cible |
|---|---|---|---|
| (écrit au prompt 01) | | | |

## Fuites de types hors de l'hôte

Types de Physics, Session, Frontend, Controls, ForceFeedback, Audio, AI atteignables depuis un champ, une propriété ou une signature d'un type en devenir `D` ou `I` (mesure par réflexion) : type, chemin, remède (`copier en donnée`, `déplacer`, `retirer de la signature`).

| Type atteint | Chemin depuis | Remède |
|---|---|---|
| (écrit au prompt 01) | | |

## Conversions de représentation sans règle tolérées dans le contrat

| Type.Méthode | Raison |
|---|---|
| (écrit au prompt 01) | |

## Lectures du launcher (comptage seulement)

Nombre de types de l'hôte lus par `RacingGame.Launcher`, sans classement : sert à la question ouverte Q1.

## Risques et ordre

Écrits au prompt 01 : classes de logique appelées par Godot et leur remède, types qui changeraient une disposition (question ouverte), appels par élément à regrouper.
