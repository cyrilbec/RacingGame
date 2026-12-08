# Phase de finition graphique (systématique)

Lue par le sous-agent rédacteur de l'étape 3b, pas par l'orchestrateur. Plan de finition complet : contrats, vague parallèle, intégration, preuves. Objectif : même niveau graphique pour tous les circuits (pneus, murs, grillages, vibreurs, sols, chaussée, végétation, horizon, public, bâtiments, ponts), au moins 60 images/s en Haut.

## Principe

Le plan `NN-finition-<id>` est **rédigé après** les prompts 01 à 07 de l'import, à partir de leurs « Acquis » et de l'inventaire du GLB (`inventory_glb.py`), jamais avant : seuls les chantiers dont le mod a besoin sont retenus. Même worktree et même branche que l'import. Rédaction : `.claude/skills/write-plan/SKILL.md`, sous-agent `sonnet`, high, sans question à l'utilisateur.

## Chantiers candidats (un prompt chacun, vague parallèle sur fichiers propres distincts)

| Chantier | Retenu si l'inventaire montre… | Outil |
| --- | --- | --- |
| Murs de pneus instanciés | des piles de pneus lourdes en triangles | `place_objects.py`, familles `tyres`, `tyre_front` |
| Clôtures, poteaux, glissières | grillages, `armco`, poteaux en maillages lourds ou en cartes | `place_objects.py`, `street_furniture.py` |
| Murs béton et affiches | murs plats, panneaux publicitaires | calque `WallBlocks` (`layers`), affiches en `anisotropic` (`materials`) |
| Pied de mur | murs posés sur la piste ou un dévers, jonction nette au sol | `build_wall_foot.py --stage content/stages/<id>` d'après `dressing/<id>_wallfoot.json` (`walls`, `ground` et `lowTolerance` si besoin, `objects`) ; couverture ≥ 80 % affichée, sinon réglages du circuit |
| Vibreurs à dents | bandes de vibreurs sans relief | `build_kerbs.py`, lot, scénario « dents : <id> » |
| Herbe, gravier, terre | sols en aplats | shaders de sol, `multilayer` |
| Chaussée et stands | asphalte uni, dalles claires | `build_patches.py`, `ribbons.json` |
| Buissons et arbres | cartes de feuillage, aplats gris | `place_undergrowth.py`, `species.json` (essences du climat du circuit, jamais d'autre région) |
| Bâtiments, véhicules, mobilier | maillages bruts, matériaux ternes | familles de `materials_look.json` |
| Ponts et tunnels | passages couverts | `underpasses`, `shadows` `TwoSided` (`materials`) |
| Public, camping, paddock | zones vides | `place_dressing.py`, `dressing/<id>.json` |
| Forêt, sous-bois et horizon | horizon nu | `place_undergrowth.py`, `dressing/<id>_horizon.json` |

Un chantier sans objet pour ce circuit est omis, avec la raison dans `contexte.md`. Un défaut parqué de `retours.md` qui touche un chantier y est repris.

## Forme du plan

- Prompt 01 : base, inventaire, repères de route (`--road-frames`), repères des virages ; contrats `contrat-parallele.md`, `contrat-outils.md`, `contrat-budget.md` rédigés pour ce circuit (noms d'outils revérifiés par grep).
- Vague 1 : un prompt par chantier retenu, parallélisable, fichiers propres, fragments `pNN.*.json`, interdits : Godot, import, captures.
- Intégration : fusion des fragments, chaîne `build-trackside.ps1` rejouée, import Godot, contrôles ciblés.
- Preuves : vues `gpu: true`, `gpu_ms` ≤ 16,7 ms en Haut, ablation si dépassement, revue du diff limitée aux données du circuit.
- Pas de prompt de finalisation propre : la finalisation est le prompt 08 de l'import (documentation, `essai-final.md`, archivage des deux plans).

## Règles

- `materials_look.json` s'écrit en `"version": 2` ([format](../../../content/stages/README.md#materials_lookjson-version-2)) : `families`, `materials`, `layers`, `ground`, `vegetation`, `water`, `nodes`, `emitters`, `lights`. Les anciennes clés de la version 1 ne sont plus lues. Un nouvel effet = un nouveau type du contrat (`RacingGame.Host.Contract/StageLook.cs`), traité par les deux clients ; jamais une clé propre à un circuit.
- Toute nouveauté est pilotée par un fichier ou une clé du circuit ; sans eux, les autres circuits donnent les mêmes octets. `obstacles.json` et `terrain.bin` ne changent jamais.
- GLB modifié par `build-trackside.ps1` seulement, jamais `-Store` depuis le worktree ; mod en lecture seule ; textures CC0 ou générées, aucune marque réelle ajoutée.
- Ni suite headless complète ni `verify-quick` ; aucune prise d'écran ouverte pour juger le rendu ; un seul processus Godot ou `dotnet` à la fois hors vague 1.
- Défaut d'un outil commun (générateur à constante propre à un circuit) : le généraliser par une clé, avec les mêmes octets pour les circuits livrés.
- Cible de budget non tenue après deux itérations : coût par poste dans « Acquis », sans bloquer ; annoncé à l'essai final.
