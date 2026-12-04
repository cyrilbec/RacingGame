# Chantier « arbres 3D de Sebring » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-03)

- **Symptôme** : à Sebring, les arbres importés d'Assetto Corsa sont des cartes détourées croisées. Ils paraissent plats dès qu'on ne les voit plus de face, leur pied flotte et ils n'ont aucun volume en vue pilote.
- **Réussi si** :
  - mesurable : tous les arbres en cartes (nœud `A`) et les palmiers du pont sont remplacés par des arbres 3D. Aucune couronne n'empiète sur la piste. Le coût des arbres est au plus de 3 ms GPU en Haut 1080p (vue `depart` de Sebring, écart avec la capture de référence) ;
  - essai en jeu : un tour de Sebring en Porsche 992 Cup, vue cockpit puis vue extérieure. Les arbres ont du volume sous tous les angles, sans saut visible entre niveaux de détail ni scintillement, et ne gênent pas la lecture des virages.
- **Priorité** : qualité visuelle d'abord, dans le budget de 3 ms. Le budget Haut ≤ 7 ms du plan 37 est donc à réviser : les arbres s'y ajoutent, ce que l'utilisateur a choisi.
- **Hors périmètre** :
  - les 557 bandes de forêt de l'horizon (`SEBRING_6_0118.001`), qui restent en 2D ;
  - les collisions ;
  - le client Unreal : le format `vegetation.json` et les `.glb` lui restent exploitables, mais il n'est pas branché ici ;
  - Imola ;
  - toute modification de l'import AC.

## Faits établis (2026-12-03)

- **Cartes à remplacer** (mesure ad hoc sur `sebring.glb`) :
  - nœud `A`, matériau `TREES_SEBRING_1` : ≈ 3 466 arbres (12 312 quads ; hauteur p10/50/90 = 5,7 / 8,5 / 12,7 m ; largeur p50 = 4,8 m) ;
  - palmiers du pont : `SEBRING_3_0773` (troncs 3D, matériau `PALMTREEBARK_1`, ≈ 68 troncs, 6 m de haut) et `SEBRING_3_0821` (palmes en cartes, `SEBRING_PALMSBRIDGE_1`).
- **Atlas** `SEBRING_TREESCARD_1LIGHTERdesatnew` (4096²) : 10 feuillus à gauche (chênes larges et plats, ronds, élancés) et 8 palmiers à droite (grands et fins, plus trapus avec gaines). D'où les 5 essences du plan.
- **Prototype validé** par l'utilisateur sur rendu : chêne de Virginie, `tools/blender/vegetation/live_oak.py` (commit `7bad36a`), environ 38 000 triangles et 6 500 cartes.
  - Leçons de rendu :
    - feuillage en touffes de cartes orientées au hasard ;
    - lumière portée par des normales personnalisées (touffe + couronne) ;
    - revers des cartes éclairé comme la face, sinon des éclats noirs apparaissent ;
    - dessous de la couronne dégagé près du tronc ;
    - remplissage du dôme par des branches qui poussent vers l'enveloppe.
- **Client** :
  - `StageCatalog.LoadVisual` (`src/RacingGame.Client/Track/StageCatalog.cs` l.17-38) charge le GLB, puis `StageMaterials.Apply(visual, packageDirectory)` lit `materials.json` dans le dossier du circuit. Le client lit donc déjà des fichiers du package : `vegetation.json` suit ce chemin, sans changer `StagePackage` ni la physique ;
  - `GrassBlades.cs` sert de modèle pour `MultiMeshInstance3D`.
- **Repères** : `route.json` est en ISO 8855 (x avant, y gauche, z haut). Godot = (−y, z, −x) (`EngineCoordinates.Direction`, `src/RacingGame.Frontend/EngineCoordinates.cs` l.29-34). Le GLB est dans le repère Godot.
- **Plan 37** (exécuté sur `plan/37-maj`) apporte `RenderQualitySettings`, `RenderFeature`, l'outil `capture-track-render.ps1` (`gpu.txt`) et, au prompt 19, `Foliage.gdshader` (vent, lumière traversante). Décision de l'utilisateur : lancer ce plan **après** la fusion du plan 37 dans `main`.
- **Unreal** : import hors ligne par `tools/unreal/import_content.py`, sans chargement à l'exécution.
- **Blender** : `C:\Program Files\Blender Foundation\Blender 5.3\blender.exe`, avec numpy embarqué.

## Options étudiées

| Option | Verdict |
|---|---|
| A. Améliorer les cartes AC (cartes croisées, normales sphériques) | Écartée : reste en 2D, ne répond pas à la demande. |
| **B. Essences 3D procédurales (Blender), 3 niveaux de détail + imposteurs 8 vues, `vegetation.json`, instanciation** | **Retenue** par l'utilisateur. |
| C. B + imposteurs octaédriques (R. Brucks, « Octahedral Impostors », 2018) ou modèles du commerce | Écartée : 1 à 2 prompts de plus. Les arbres sont vus depuis le sol, où 8 vues suffisent, et le commerce n'a pas d'essences de Floride aux licences sûres. |

Choix internes :
- **LOD par le CPU** : une `MultiMesh` par (essence, variante, niveau), tampons réécrits à 10 Hz, fondu tramé de 0,3 s par `INSTANCE_CUSTOM`. Les plages de visibilité de Godot par nœud ont été écartées : elles s'appliquent à un bloc entier, donc des blocs de 32 m auraient produit environ 18 000 nœuds, et des blocs plus gros auraient fait changer de niveau des groupes d'arbres d'un coup.
- **Échelle à l'exécution** : `vegetation.json` donne la hauteur voulue et le rayon de couronne permis, et le client calcule l'échelle d'après la boîte englobante du modèle. Ainsi le prompt 01 ne dépend pas des modèles.

## Pré-mortem

| Cause d'échec | Parade |
|---|---|
| Couronnes de 25 m sur la piste (cartes larges de 4,8 m) | `rMax` d'après la distance à l'axe (prompt 01), test unitaire, contrôle Godot |
| Coût GPU explosé (3 500 arbres, ombres) | Budgets de triangles par niveau, mesure `gpu_ms`, réglage dédié (prompt 07) |
| Saut entre niveaux ou imposteur d'une autre teinte | Imposteurs cuits depuis le même modèle, fondu tramé, planches `ligne` et `arbres-loin` |
| Essence jugée laide | Règle `rendu` : planche approuvée par l'utilisateur avant `Fait` |
| Arbres mal placés (repère, pied qui flotte) | Contrôle sur la route (médiane de distance de l'asphalte à l'axe), pied posé au bas de la carte −0,2 m |
| Revers des cartes noirs, alpha qui fourmille (FSR2) | Normale non retournée dans le shader, alpha haché du plan 37, essai en jeu |
| Conflit avec le plan 37 | Lancement après sa fusion, prompt 01 bloquant sinon |

## Décisions

- 2026-12-03 : option B, essences 5 × 3 variantes, budget ≤ 3 ms en Haut, lancement après le plan 37 (choix utilisateur). Branche tirée de `main` avec le commit du prototype, puis `main` fusionnée au prompt 01.
