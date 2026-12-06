# Contrat — créer une essence

Lu par les prompts 03 à 10. Procédé : `content/vegetation/README.md` (« Méthode d'ajout d'une essence »). Modèles : feuillu `tools/content/blender/vegetation/species/live_oak.py` et `hd_tree.py` ; palmier `species/washingtonia.py` et `hd_palm.py` ; pin `species/slash_pine.py` (données seules sur `hd_tree`).

## Dimensions et budgets visés

Triangles LOD0 / LOD1 / LOD2 ; `heightM`, `crownRadiusM`, `trunkRadiusM` à ±15 % des photos, sinon signaler l'écart. `kind` : `palm` ou `broadleaf` (le pin reste `broadleaf`, comme `slash_pine`).

| Essence (`id`) | Nom | Socle | Budget | `heightM` | `crownRadiusM` | `trunkRadiusM` |
|---|---|---|---|---|---|---|
| `canary_palm` | palmier des Canaries (Phoenix canariensis) | `hd_palm` | 10 000 / 1 100 / 300 | 13,0 | 4,5 | 0,40 |
| `ficus` | ficus (Ficus microcarpa) | `hd_tree` | 15 000 / 4 500 / 950 | 14,0 | 9,0 | 0,60 |
| `jacaranda` | jacaranda (J. mimosifolia) | `hd_tree` | 12 000 / 3 500 / 800 | 12,0 | 6,0 | 0,30 |
| `eucalyptus` | eucalyptus (E. globulus) | `hd_tree` | 12 000 / 3 500 / 800 | 22,0 | 6,0 | 0,45 |
| `loblolly_pine` | pin à encens (Pinus taeda) | `hd_tree` | 12 000 / 3 000 / 700 | 26,0 | 4,5 | 0,30 |
| `tulip_poplar` | tulipier de Virginie | `hd_tree` | 15 000 / 4 500 / 950 | 28,0 | 7,0 | 0,45 |
| `sweetgum` | liquidambar | `hd_tree` | 14 000 / 4 000 / 900 | 22,0 | 6,0 | 0,35 |
| `hickory` | caryer (Carya) | `hd_tree` | 14 000 / 4 000 / 900 | 24,0 | 8,0 | 0,40 |

## Règles du procédé

- Module `species/<id>.py` : données seules (charpente dessinée d'après les photos, trous, variantes, budgets, textures) ; 5 lignes de morphologie en tête (port, tronc, charpente, feuille, écorce). Ce que le socle ne permet pas s'ajoute au socle par un paramètre dont le défaut laisse les essences existantes **identiques** (mêmes GLB).
- Feuillu : une branche par touffe, rameaux en cartes hexagonales (4 triangles LOD0, quads LOD1 et LOD2), bois simplifié (Douglas-Peucker). Cartes : normales identiques des deux côtés, triangles tournés vers un observateur au sol, `ao` en couleur de sommet.
- Textures calculées (numpy, graine fixe, deux exécutions identiques). Plafonds : feuillage ou palmes et normale 2048 × 2048 ; écorce et normale 1024 × 2048.
- Matériaux `Bark`, `Leaves` ; extras du LOD0 `heightM`, `crownRadiusM`, `trunkRadiusM`. 3 variantes nettement différentes.
- `content/vegetation/species.json` : les 8 entrées sont inscrites d'avance par le prompt 16, dans l'ordre `canary_palm`, `ficus`, `jacaranda`, `eucalyptus`, `loblolly_pine`, `tulip_poplar`, `sweetgum`, `hickory` (le rang fixe la graine : ne rien réordonner, ne pas toucher au fichier).

## Déroulé d'une essence (prompts 03 à 10, en parallèle)

Chaque prompt ne touche que ses propres fichiers : `species/<id>.py` et le dossier de sortie de son essence. Ni `dotnet build`, ni import Godot, ni `verify-vegetation.ps1`, ni `species.json`, ni README, ni `sync-assets.ps1`, ni commit : tout cela est fait une fois par le prompt 17. Un changement de socle (`hd_tree.py`, `hd_palm.py`, `common.py`) est interdit en parallèle : s'il est indispensable, `Bloqué (échec : socle à modifier : <paramètre>)`.

1. Photos : `<dépôt>-ressources/references/arbres/<id>/` (prompts 01 et 02). Dossier vide ou absent : `Bloqué (information manquante : photos de <id>)`, rien de modifié. Les lire ; les mesures viennent d'elles et du tableau.
2. Écrire le module, puis `./tools/content/blender/vegetation/build-vegetation.ps1 -Species <id>`.
3. Contrôle **chiffré, sans ouvrir de PNG** (ni planche ni capture) : triangles par niveau ≤ budget, `heightM`, `crownRadiusM`, `trunkRadiusM` à ±15 %, 3 variantes différentes (comptes de triangles distincts), deux builds identiques. Le rendu est jugé par l'utilisateur en jeu.

Compte rendu : triangles par niveau, mesures des variantes, fichiers produits.

## Intégration (prompt 17)

`dotnet build RacingGame.sln -c Debug` ; import Godot (`Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe --headless --path src/clients/RacingGame.Client.Godot --import`, relancé si une texture n'a pas de `.import`) ; `./tools/godot/verify-vegetation.ps1` (4 circuits) ; une ligne par essence au tableau de `tools/content/blender/vegetation/README.md` ; `./tools/content/sync-assets.ps1 -Collect` ; commit unique des modules, README, `.import` et PNG des 8 essences, chemins explicites.
