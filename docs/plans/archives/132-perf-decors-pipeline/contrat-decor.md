# Contrat — plan de regroupement du décor

Lu par les prompts 03 à 08. Un prompt peut ajouter, pas renommer. Le cœur décide, les clients appliquent sans recalculer.

## Planificateur du cœur (`RacingGame.Frontend.Scene`, fichier `SceneryPlanner.cs`)

```csharp
public readonly record struct SceneryNode(string Name, string Mesh, IReadOnlyList<string> Materials,
    Vector3 Min, Vector3 Max, int Triangles, bool Excluded);   // boîte en repère monde du GLB (m), Materials distincts dans l'ordre du fichier
public enum SceneryGroupKind { Merge = 0, Instance = 1 }
public sealed record SceneryGroup(string Id, SceneryGroupKind Kind, int CellX, int CellZ, string Mesh, IReadOnlyList<string> Nodes);
public sealed record SceneryPlan(float ZoneMeters, IReadOnlyList<SceneryGroup> Groups);
public static class SceneryPlanner { public static SceneryPlan Plan(IReadOnlyList<SceneryNode> nodes, float smallMeters); }
```

Constantes internes : `ZoneMeters` = 120, `InstanceMinCount` = 8, `GroupMaxTriangles` = 200 000. Le plan les publie seulement par `ZoneMeters`.

Algorithme (`c` = centre de la boîte, `L` = plus grand côté de la boîte) :
1. Éligible : `!Excluded`, `Name` non vide et porté par un seul nœud de la liste, `Triangles > 0`, `L <= smallMeters` (10,0 admis, 10,001 refusé).
2. Cellule : `CellX = floor(c.X / ZoneMeters)`, `CellZ = floor(c.Z / ZoneMeters)` (120,0 : cellule 1 ; -0,1 : cellule -1).
3. Instance : éligibles de même (cellule, `Mesh` non vide), au moins `InstanceMinCount` : un groupe `Instance`, `Mesh` renseigné, nœuds dans l'ordre d'entrée.
4. Merge : les autres éligibles, par cellule, dans l'ordre d'entrée, coupés en paquets : un paquet se ferme quand ajouter le nœud suivant dépasserait `GroupMaxTriangles` (un paquet non vide). Un paquet d'un seul nœud est abandonné (le nœud reste individuel). `Mesh` = `""`.
5. Identifiant `m<CellX>_<CellZ>_<n>` ou `i<CellX>_<CellZ>_<n>` (`n` = rang dans (type, cellule) depuis 0). Tri des groupes : type (Merge avant Instance), `CellX`, `CellZ`, `n`.

Cas de référence (zone 120, petit 10, tous `Triangles` 100 sauf mention) :
- 3 nœuds de maillages distincts, centres (10, 30), (20, 50), (100, 100) en (X, Z) : 1 groupe `m0_0_0`, nœuds dans l'ordre.
- 8 nœuds du maillage `M` dans une cellule : 1 groupe `i0_0_0` (type Instance, `Mesh` = `M`). 7 nœuds : 1 groupe `m0_0_0` de 7 nœuds.
- Centre X 119,9 : cellule 0 ; 120,0 : cellule 1 ; -0,1 : cellule -1.
- Deux nœuds de même nom, ou `Excluded` : jamais dans un groupe.
- 5 nœuds de 90 000 triangles dans une cellule : `m0_0_0` (nœuds 1, 2), `m0_0_1` (3, 4) ; le 5e est abandonné. 3 nœuds de 120 000 : aucun groupe.
- Borne : 4 cellules de 100 nœuds distincts : 4 groupes ; les mêmes cellules avec 1 000 nœuds : 4 groupes. 80 nœuds d'un maillage dans une cellule, puis 800 : 1 groupe `Instance` dans les deux cas.

## Entrées du cœur (`StageSceneDescription`, `GlbInfo`)

`GlbInfo.SceneryNodes()` lit nœuds, maillages, accesseurs et matériaux du JSON du GLB : boîte monde = union des accesseurs `POSITION` (`min`, `max`) du maillage, transformée par la matrice monde du nœud (matrice ou TRS, parents composés) ; `Triangles` = somme des accesseurs d'indices / 3 (sommets / 3 sans indices) ; `Materials` = noms des matériaux des primitives. `Excluded` si le nœud a des enfants, ou si l'un de ces noms est présent : nœuds `Roles.HiddenNodes`, `Look.Nodes` de type `WindSway` ; matériaux `MaterialClasses` (sol, herbe, feuillage, multicouches, route), `ReplacedMaterials`, `Roles.Road`, `Roles.SoilLook`, noms `KeepFullDetail` de `Look.Nodes`, `Assets` de `NightLights.EmissiveMaterials`, ou matériau `alphaMode` = `BLEND`. Les nœuds de visuels mobiles (`rg_ts_visuals`) restent à repérer par grep et sont exclus de même.

## Publication

`StageSceneInfo.Scenery` (`StageSceneryInfo(float ZoneMeters, IReadOnlyList<SceneryGroupInfo> Groups)` et `SceneryGroupInfo(string Id, int Kind, int CellX, int CellZ, string Mesh, IReadOnlyList<string> Nodes)`, modèle `RibbonInfo`), calculé par `SessionInfoBuilder` avec `SceneRules.SmallSceneryMeters`. JSON : clé `sceneryPlan` = `{ "zoneMeters", "groups": [ { "id", "kind": "merge"|"instance", "cellX", "cellZ", "mesh", "nodes": [...] } ] }`, toujours présente (groupes vides possibles), version du JSON inchangée.

## Godot (`Track/StageSceneryBatching.cs`, `StageSceneryBatching.Apply(Node3D visual, StageSceneryInfo plan, float distance)`)

Appelé par `StageVisualLoader.Load` (spéciale non partagée) avant tout autre traitement, si `RenderQualitySettings.SceneryBatching`. Index unique nom -> `MeshInstance3D` (nom répété : ignoré). Un membre est ignoré (reste en place, compté `ignores`) sauf si : `Mesh` est un `ArrayMesh`, pas de `MaterialOverride` ni de surface de substitution, `Skin` nul, `LodBias` 1, portées de visibilité nulles, `Visible`, aucune surface hors triangles, aucun enfant. `T` = transformation du repère de `visual` à celui du membre (chaîne des parents sans `visual`, comme `StageMaterials.LongestSide`).
- Merge : un `MeshInstance3D` `Fusion_<Id>` enfant de `visual`, une surface par matériau (même référence de ressource, ordre de première apparition), sommets par `T`, normales par l'inverse transposée de `T.Basis` (normalisées), tangentes xyz par `T.Basis` (w conservé), UV, UV2, couleurs et indices repris (décalés) ; canal absent chez un membre : omis de la surface. LOD 0 seul. Membres libérés.
- Instance : membres au même `Mesh` (référence) que le premier membre éligible ; un `MultiMeshInstance3D` `Instances_<Id>` (`TransformFormat` 3D, `InstanceCount`, une transformation `T` par instance). Moins de 2 membres éligibles : groupe laissé tel quel.
- Les deux : méta `rg_merged` = true ; si `distance > 0`, `VisibilityRangeEnd = distance + ZoneMeters` et `VisibilityRangeFadeMode = Disabled`.
- Journal : `FUSION <id> groupes=G fusionnes=N instances=M ignores=K noeuds_avant=A noeuds_apres=B ms=T` (`noeuds` = `MeshInstance3D` + `MultiMeshInstance3D` sous `visual`).
- `StageOccluders.Candidates` saute les nœuds à méta `rg_merged`.

## Unreal (`tools/unreal/rg_scenery.py`)

`members(group, assets)` (pur, testable sans Unreal) : pour chaque nom de nœud du groupe, l'asset de `nom_asset(nom)` s'il existe dans `assets`, sinon ignoré. `apply(scene, ...)` appelé par `build_map` : Merge = acteurs des membres fusionnés en un seul (`merge_static_mesh_actors`), `configure_stage_mesh` sur le résultat ; Instance = un acteur à `InstancedStaticMeshComponent`, une instance par nœud (transformation du nœud, repère Unreal de `to_unreal`). Membre introuvable, maillages différents dans un groupe Instance : ignoré. Journal : `RG_IMPORT decor <stage> : groupes=G fusionnes=N instances=M ignores=K acteurs_avant=A acteurs_apres=B`. Sans `sceneryPlan` dans la description : erreur « DLL de l'hôte périmée » (modèle `_stage_block`).

## Réglage

`HostRenderSetting.GodotSceneryBatching` = 117 ; groupe « Monde » ; libellé « Décor : regroupement des petits objets » ; choix 0 « Non », 1 « Oui » ; préréglage 1 aux quatre qualités ; lu par `StageVisualLoader`.
