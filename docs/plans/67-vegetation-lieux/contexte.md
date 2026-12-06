# Contexte — végétation des lieux réels

## Constat (2026-12-06)

Audit des `vegetation.json` : le registre `content/vegetation/species.json` ne contenait que des essences du sud-est des États-Unis, et l'extraction depuis les mods Assetto Corsa y classe les cartes sans considérer le lieu.

| Circuit | Constat | Traité |
|---|---|---|
| Sebring | cohérent ; 305 washingtonia non natifs | remplacés par `sabal` (prompt 13) |
| Daytona | 239 washingtonia, 9 sabals | idem |
| Road Atlanta | pin d'Elliott et chêne de Virginie (plaine côtière) en Piémont | prompts 07 à 10, 14 |
| Long Beach | ≈ 1 800 arbres de Floride sur 3 851 | prompts 03 à 06, 13 |
| Imola | aucune végétation 3D | plan 66 (`plane_tree`, `lombardy_poplar`, `italian_cypress`) |

Une correction manuelle (washingtonia → sabal à Daytona et Sebring, live_oak → laurel_oak à Road Atlanta) a été faite sur `main` hors plan, non commitée au moment de la rédaction ; le remap du prompt 13 est idempotent et la reproduit.

## Fiche de cadrage

- Symptôme : arbres d'une autre région que le circuit réel.
- Réussi si : `check_flore.py` `OK` sur les quatre circuits ; essai en jeu : à Long Beach, palmiers (washingtonia, Canaries), ficus, eucalyptus, jacaranda, chênes, aucun sabal ni laurier-chêne ; à Road Atlanta, pins à encens, tulipiers, liquidambars, caryers, chênes.
- Priorité : fidélité botanique, puis coût GPU (budgets par essence), puis durée.
- Hors périmètre : Imola (plan 66), arbres à floraison ou feuilles d'automne, saisons.

## Décisions

- Périmètre Long Beach + Road Atlanta ; huit essences (choix de l'utilisateur : tout ce qui était proposé, caryer et eucalyptus compris).
- Chêne côtier de Californie et chênes du Piémont : chênes existants (même genre, aucune essence créée).
- Remplacement par règles à graine fixe sur le `vegetation.json` existant plutôt que réextraction : conserve positions et tailles, évite de dépendre des GLB de mods non versionnés ; la même fonction sert à `extract_card_trees.py` pour qu'un réimport reproduise le résultat.
- Les buissons `scrub` restent pour les deux circuits (arbustes ornementaux ou de sous-bois génériques) ; `saw_palmetto` (Floride) est remplacé par `scrub` à Long Beach.
- Les photos sont cherchées automatiquement par sous-agent (méthode du README de `content/vegetation`).

## Options écartées

- Réutiliser les essences existantes pour Long Beach et Road Atlanta : reste faux botaniquement.
- Réextraire les arbres depuis les mods : coûteux, dépend de fichiers non versionnés, change positions et nombres.

## Pré-mortem

- Essence mal proportionnée : contrôle chiffré de `heightM` et du rayon, essai en jeu par essence.
- Rang de `species.json` en conflit avec le plan 66 : règle d'index.
- Retour des essences hors zone au prochain réimport : `check_flore.py` et la clé `remap` des configurations.
- Coût GPU : budgets triangulaires du contrat ; essais en jeu au prompt 13 (Long Beach, ville dense).
