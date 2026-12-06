# Contrat — flore d'Imola (plan 67 appliqué à Imola)

Lu par les prompts 01, 08, 12, 13 et 16 à 18. Le plan 67 (« vegetation-lieux », archivé avant le lancement de celui-ci) impose une flore par lieu réel : `tools/content/check_flore.py` (tableau des essences autorisées par circuit), `tools/content/assetto_corsa/remap_species.py` (clé `remap` des configurations), procédé de création d'essence : `content/vegetation/README.md`.

## Flore d'Imola (Émilie-Romagne, vallée du Santerno)

| Circuit | Lieu | Autorisées |
|---|---|---|
| `imola_2024` | Imola, parc des Acque Minerali | `plane_tree`, `lombardy_poplar`, `italian_cypress`, `slender_oak`, `scrub` |

Dominantes : `plane_tree` (parc, bords de piste), `lombardy_poplar` (alignements, horizon), `italian_cypress` (talus, enceintes), chênes et buissons en appoint. Aucune essence américaine du sud-est (palmiers, pins, `live_oak`, `laurel_oak`).

## Essences manquantes

Une essence autorisée absente de `content/vegetation/species.json` est **manquante** et se crée, jamais se contourne par une essence d'un autre climat. Ici : les trois essences des prompts 16 à 18 (dimensions et budgets dans chaque prompt, 5 variantes ; le plan 67 en fait 3 pour les siennes). Une essence ajoutée en cours de route (relevé du prompt 01 ou du 13) : même procédé, rang à la fin de `species.json`, tableau du README des outils de végétation mis à jour.

## Intégration (prompt 12)

1. Ajouter `imola_2024` au tableau de `check_flore.py` avec la ligne ci-dessus ; ajouter un cas à `test_check_flore.py` (essence interdite détectée, essence autorisée acceptée) sans modifier les cas existants ni leurs seuils.
2. `python -I tools/content/check_flore.py --stage imola_2024` : `OK imola_2024 <n> arbres` (toute valeur `species` de `content/stages/imola_2024/vegetation.json` et de `dressing/imola_2024*.json` autorisée et présente au registre) ; sinon corriger la source (horizon, remap), jamais le tableau pour faire passer le contrôle.
3. Si des cartes d'arbres du modèle sont extraites (prompt 08) : clé `remap` de la configuration d'Imola, essences hors flore remplacées par des essences autorisées (`remap_trees`, règles à graine fixe) ; un réimport donne le même résultat.
4. `python -I tools/content/check_flore.py` (tous les circuits) ne régresse pas : les quatre autres lignes restent `OK`.
