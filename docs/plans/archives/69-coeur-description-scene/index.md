# Chantier « coeur-description-scene » — index

Orchestrateur : Haiku, thinking low

Objectif : une seule copie des règles de la scène statique (matériaux, aspect, passages couverts, herbe, végétation, bord de piste, rubans, nœuds du véhicule), dans `RacingGame.Frontend/Scene`, lue par Godot et par l'import Unreal (API C v15).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 69-coeur-description-scene

## Règles communes

- Parallèle au plan 68 (fichiers distincts). Le plan 68 s'intègre d'abord : rebase sur la branche de campagne avant le prompt 05, qui prend la v15.
- Transcription fidèle depuis Godot : mêmes formules, même ordre, mêmes constantes ; un écart voulu se signale, il ne se décide pas dans le prompt.
- Scénarios « frontière : équivalence scène … » intouchables après le prompt 01.
- Validation : exception au règlement de `AGENTS.md` ; chaque prompt itère sur ses `RG_ONLY` ; suite complète et `verify-quick.ps1 -Client all` au prompt 08.

## Campagne 68-72 (précisions du 6 décembre 2026)

- Ordre : 68 et 69 en parallèle (fichiers distincts), 68 intégré le premier ; 70 après 68 ; 71 après 69 et 70 ; 72 après 71.
- Versions d'API réservées, non réattribuables : v14 plan 68, v15 plan 69, v16 plan 71 ; le plan 70 n'en change pas.
- « Branche de campagne » : la branche d'intégration où les plans 68 à 72 s'intègrent (pas `main`). Tout préalable « rebase » vise elle ; la condition de version (`RG_API_VERSION`, `FrameView.CurrentVersion`) se vérifie sur elle.
- Une seule instance d'Unreal à la fois dans toute la campagne : les prompts Unreal des plans 69, 70 et 71 ne tournent jamais en parallèle entre eux.
- Hors périmètre : FMOD Studio sous Unreal, shaders communs, rendu hors ligne de rejeu sous Godot.
- Les mentions « essai en jeu » se listent dans `artifacts/campagne/<campagne>/essai-final.md` (dossier hors Git du dépôt principal) ; on ne les attend jamais.
- Pas de fusion dans `main` ni de push sans demande de l'utilisateur.
## Contrats figés

- [contrat-scene.md](contrat-scene.md) : types de `Frontend/Scene` et copies dans `Host`.
- [contrat-natif-scene.md](contrat-natif-scene.md) : exports `rg_content_describe_*`, JSON, champs ajoutés au visuel du véhicule, script Python.

## Acquis

- Prompt 01 : types vides de Frontend/Scene et de Host (SceneInfo, SessionInfo.StageScene, VehicleInfo.Scene) ; 3 scénarios « frontière : équivalence scène » en échec par NotImplementedException ; Classify renvoie SurfaceFamily?, Hash uint + Unit, HashChunk avec bornes.
- Prompt 02 : SurfaceFamilyRules, StageLookSettings, Underpass (Max 16), RibbonLayout et VergeMap.Build(ReadOnlySpan<float>, Vector2) implémentés ; SceneJson (internal) lit le JSON via IContentStore (stages/<id>/<fichier>) et convertit en ISO ; VergeMap sans scénario d'équivalence.
- Prompt 03 : ScatterHash, GrassLayout.Default, VegetationLayout.Read (6606 plantes Sebring), TracksideLayout.Read (57423), StageSceneDescription.Describe ; GlbInfo (internal) lit le JSON des GLB ; TracksideInstance.Cell = (cellX<<16)|(cellZ&0xFFFF), gagne ScaleXyz et Tint ; lodMeters par objet non repris (constantes 30 et 90 m seules).
- Prompt 04 : TscnReader et VehicleSceneDescription (œil, pivot, rôles de matériaux, peinture) ; SessionInfo.StageScene et VehicleInfo.Scene remplis par SessionInfoBuilder (adversaires compris, null si contenu illisible).
- Arbitrage prompt 06 : GrassLayout gagne EdgeStart/End/Density, Cover* et CoverProbes ; Host : GrassInfo, StageSceneInfo.Grass, SceneRules (Unit, HashChunk, BuildVergeMap, constantes rubans/bord de piste/bas-côtés, MaxUnderpasses) ; opaque, road, hiddenNodes, flagNodes, familiesMinQuality, streaks, casters, lights, lodMeters restent dans Godot (rendu).
- Prompt 06 : Godot lit familles, herbe (hachage, carte des bas-côtés), plantes, bord de piste, rubans, passages couverts, look et œil dans SessionInfo ; comparaison à l'ancienne lecture JSON : 0 écart sur Imola et Sebring ; StageSceneDescription suit le visuel de stage.json (Imola avait 0 famille) ; pivot du volant non lu (Godot n'utilise que la rotation du nœud) ; œil non vérifié en jeu.
- Prompt 05 : rg_content_describe_stage, rg_content_describe_vehicle, rg_content_free (sans hôte, JSON UTF-8 sans BOM alloué par la DLL) ; API C 15, 31 exports ; rg_vehicle_visual_info 432 octets (driver_eye_m, steering_pivot_m, mètres, axes moteur) ; scénario « natif : description de scène » ; repli rg_bench --describe-stage|--describe-vehicle ; Exports.Content.cs (limite 500 lignes) ; rebase sur campagne fait. Reste : build et test Unreal (RoadApiTest 15, static_assert 432) au prompt 07.
- Arbitrage prompt 07 : la description véhicule gagne TargetDimensionsMeters, SteeringWheelGroupPath et Nodes (VehicleNode : Path, Placed, AxisX/Y/Z, Origin) dans VehicleSceneDescription, VehicleSceneInfo et le JSON de rg_content_describe_vehicle (champs ajoutés, version JSON 1, API C 15 inchangée) ; nœuds en repère Godot du parent, mètres, sans conversion ISO (documenté) ; scénario FrontiereSceneVehiculeScenarios.cs ; le prompt 07 appelle rg_content_describe_vehicle depuis le C++ (RacingHostApi) et supprime RacingTscn.
- Prompt 07 : tools/unreal/rg_scene.py (ctypes sur la DLL) alimente l'import (familles, plantes, herbe SetLayout 80 m / clairsemé 40 m) ; RacingTscn remplacé par RacingVehicleScene (JSON de rg_content_describe_vehicle) ; œil lu dans le nœud DriverEye des nodes ; import Sebring + Porsche Cup identique à la référence ; tests Unreal 20/20. Écart : regex de noms de matériaux sol/herbe/feuillage restent dans rg_ground_import.py et rg_grass.py (à lever par le correctif suivant).
- Correctif prompt 07 : MaterialClasses (soilMaterials, grassMaterials, foliageMaterials) ajoutés à la description (JSON version 1, API C 15 inchangée) ; plus aucune regex de classement dans tools/unreal/*.py ; import Sebring + Porsche Cup identique à la référence ; tests Unreal 20/20.
- Prompt 08 : suite headless complète 496 contrôles PASS, 0 FAIL ; verify-quick `-HeadlessOnly` OK (508 contrôles, banc sans AVERT) ; Unreal prepare, build OK, tests 20/20 au rerun (1er passage : échec intermittent « Wipers » temps réel, non reproduit) ; docs ARCHITECTURE, Frontend, Unreal, Host (API 15) ; plan archivé.

## Prompts

- [Prompt 01 — Types vides et scénarios d'équivalence](prompt-01.md) — Fait
- [Prompt 02 — Matériaux, aspect, passages couverts, rubans](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Placement : hachage, herbe, végétation, bord de piste](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Description du véhicule et copie dans l'hôte](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Exports de description (API C version 15)](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Godot lit la description](prompt-06.md) — Fait — dépend de 04
- [Prompt 07 — Import Unreal par la DLL, fin de RacingTscn](prompt-07.md) — Fait — dépend de 05 — essai en jeu
- [Prompt 08 — Finalisation](prompt-08.md) — Fait — dépend de 06, 07
