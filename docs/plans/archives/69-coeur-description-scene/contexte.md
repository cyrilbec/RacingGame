# Chantier « coeur-description-scene » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Origine

Étude `docs/plans/archives/clients-affichage-seuls.html` (6 décembre 2026), solution D « hybride », retenue par l'utilisateur. Ce plan est le lot « description de scène statique ». Il tourne en parallèle du plan 68 (état par image). Le plan 71 (parité Unreal) dépend de lui.

## Fiche de cadrage

- Symptôme : les règles de construction de la scène statique existent en trois copies. Godot (`Track/`, `Assembly/`) les applique en C#. L'import Unreal (`tools/unreal/*.py`) les recopie en Python : classement des matériaux (`rg_ground_import.classify`), reconnaissance de l'herbe (`rg_grass.py`), placement des arbres (`rg_vegetation_import.place`). Le client Unreal relit `model.tscn` en C++ (`RacingTscn.cpp`). Les constantes ont déjà divergé : rayon d'herbe 90 m contre 80 m, densité clairsemée 80 m contre 40 m.
- Réussi si : les scénarios « frontière : équivalence scène de piste » (matériaux et aspect, placement) et « équivalence scène de véhicule » passent. Godot et l'import Unreal n'ont plus de copie de ces règles. `RacingTscn.cpp` est supprimé. En jeu, Godot est identique à l'œil sur Imola et Sebring, et Unreal réimporté (`prepare.ps1 -Force`) est identique à l'œil sur Sebring.
- Priorité : une seule source de règles, puis aucun écart visuel, puis la durée.
- Hors périmètre : shaders (restent par moteur, contrat de `docs/portage-moteur.md`), état par image (plan 68), portage des fonctions absentes d'Unreal (plan 71), `FarHeightBaker` (outil de pré-calcul propre à Godot, sans objet sous Unreal, Nanite).

## Faits établis (inventaire du 6 décembre 2026)

- Règles pures déjà isolées dans Godot : `SurfaceFamilies.Classify` (Track/SurfaceFamilies.cs ~209, regex lues dans `materials_look.json`) ; hachages `GrassBlades.Hash` (~454) et `RoadScatter.Hash` (~477, LCG 1103515245, masque 0xFFFFFF) et `HashChunk` (~454, FNV 1099511628211) ; `VergeField.Build` (~64, sans Godot) ; `StageLook.Load` (~18) ; enregistrement `Underpass` de `WorldEnvironmentBuilder.AddUnderpasses` (~136) ; choix d'espèce de `VegetationField.TryAttach` (~67) ; cellules de 25 m et LOD 30/90 m de `TracksideField` ; `RoadRibbons.TryAttach` (~29, `ribbons.json`).
- Constantes d'herbe (Godot) : pavé 6 m, rayon 80 m, marge 3 m, ombre 5 m, densité pleine 9 m, clairsemée 40 m, lointaine 0,25, 48 points par côté, 8 brins par touffe, pas 16.
- Frontend porte déjà le contenu : `IContentStore`, `DirectoryContentStore`, `StageCatalog`, `VehicleCatalog` (src/RacingGame.Frontend/Content).
- Python ne charge aucune DLL aujourd'hui. Il lit les JSON et le chunk JSON des GLB.
- API C : `RG_API_VERSION` 13 (`include/rg_host.h:15`). Exports : `[UnmanagedCallersOnly(EntryPoint = "rg_…")]` et `ExportErrors.Fail` (Exports.cs). Blocs mis en cache par `NativeHost` (`VehicleVisualBlock`, ~76-81).

## Décisions

- Descriptions dans `RacingGame.Frontend/Scene/` : pas de nouveau projet, graphe des dépendances inchangé. `Host` les recopie dans ses propres types (`StageSceneInfo`, `VehicleSceneInfo`), car aucune signature publique de `Host` ne porte un type de `Frontend`.
- Versions : v14 est réservée au plan 68 (FrameView v11), v15 à ce plan. Le plan 68 s'intègre d'abord dans la branche de campagne ; ce plan s'y rebase avant son prompt 05.
- L'import Python lit la description par ctypes dans la DLL publiée (`rg_content_describe_*`, JSON UTF-8, sans hôte ni verrou du dossier utilisateur, donc compatible avec Godot et Unreal lancés en même temps). Si ctypes échoue dans l'éditeur, repli : `rg_bench --describe-stage` écrit le même JSON.
- Constantes d'herbe : celles de Godot font foi. Unreal passe à 80 m et 40 m. Point ouvert : si l'essai en jeu Unreal montre un coût trop élevé, ajouter une borne par préréglage dans `RacingRenderQuality`, jamais une seconde constante de règle.
- Repère : ISO 8855 dans la description, conversion à la frontière par `EngineCoordinates`.

## Options écartées

- Laisser la scène statique par moteur (solution A de l'étude) : garde trois copies, et un troisième moteur réécrirait environ 4 000 lignes.
- HUD et scène entièrement déclaratifs (solution C) : coût de 42 prompts, risque de rendu élevé.

## Points ouverts (question de périmètre laissée sans réponse le 6 décembre 2026)

- FMOD Studio sous Unreal, rendu hors ligne de rejeu sous Godot, shaders communs : non tranchés, hors de ce plan.
