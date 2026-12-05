# Contrat — calque de route en décalques maillés

## Découpage en blocs (`Source/RacingGame/RacingRoadMesh.h/.cpp`, logique pure)

```cpp
struct FRacingRoadChunk
{
	int32 Index = 0;              // k
	float BaseStationM = 0.f;     // 64 * k
	TArray<FVector> Positions;    // cm, repère Unreal (positions de l'hôte telles quelles)
	TArray<FVector> Normals;
	TArray<FVector2D> Uvs;        // (station - BaseStationM, décalage)
	TArray<int32> Triangles;      // indices locaux
};

namespace RacingRoad
{
	constexpr float ChunkLengthM = 64.f;
	TArray<FRacingRoadChunk> BuildChunks(const rg_vec3* Positions, const rg_vec3* Normals, const rg_vec2* Uvs,
		int32 VertexCount, const int32* Indices, int32 IndexCount);
}
```

Algorithme : pour chaque triangle (i0, i1, i2), `s = min(uv[i0].x, uv[i1].x, uv[i2].x)`, `k = floor(s / 64)`. Le bloc `k` reçoit le triangle. Ses sommets sont ajoutés une seule fois par bloc (table indice global → indice local), avec l'UV locale `(uv.x − 64k, uv.y)`. Les blocs sont rendus triés par `k` croissant. Triangle avec un indice hors bornes : ignoré, compté dans le journal.

Test d'automatisation `RacingGame.Road.Chunks` (`Source/RacingGame/Tests/RoadChunksTest.cpp`), valeurs exactes :

1. Quatre sommets, UV x = 63, 63, 65, 65, y = −1, 1, −1, 1 ; triangles (0,1,2), (1,3,2) → 1 bloc, `k` = 0, base 0, 4 sommets, UV x locales 63, 63, 65, 65.
2. Mêmes sommets avec UV x = 130, 130, 140, 140 → 1 bloc, `k` = 2, base 128, UV x locales 2, 2, 12, 12.
3. Cinq sommets, UV x = 127,9 ; 127,9 ; 140 ; 140 ; 150 ; triangles (0,1,2) et (2,3,4) → 2 blocs, `k` = 1 (3 sommets, UV x locales 63,9 ; 63,9 ; 76) et `k` = 2 (3 sommets, UV x locales 12 ; 12 ; 22). Le sommet 2 est dupliqué.
4. Indice 99 sur 5 sommets → triangle ignoré, aucun bloc.

## Acteur `ARacingRoadSurface` (`Source/RacingGame/RacingRoadSurface.h/.cpp`)

- Créé dans `ARacingGameMode::StartPlay`, après `ARacingEnvironment` (`RacingGameMode.cpp` l.115-127), si un hôte est démarré (jeu ou capture).
- `Tick` : tant que le calque n'est pas construit, `GetRoadOverlay`. Dès `ready` = 1, `BuildChunks`, puis un `UProceduralMeshComponent` par bloc, attaché à la racine, à l'origine du monde :
  - sections 0, 1 et 2 : même géométrie (`CreateMeshSection(i, Positions, Triangles, Normals, Uvs, {}, {}, false)`) ;
  - matériaux : section 0 = `MID_Color`, 1 = `MID_Surface`, 2 = `MID_Normal` (trois instances dynamiques partagées par tous les blocs, contrat-route.md) ; au prompt 04, les trois sections portent `M_RgRoadDebug` ;
  - `SetCollisionEnabled(NoCollision)`, `SetCastShadow(false)`, `bAffectDistanceFieldLighting = false`, `SetCustomPrimitiveDataFloat(0, BaseStationM)`.
- Module `ProceduralMeshComponent` : dépendance dans `RacingGame.Build.cs` et greffon `{ "Name": "ProceduralMeshComponent", "Enabled": true }` dans `RacingGame.uproject`.
- Journal `RG_ROAD calque …` (contrat-capture-route.md).

## Matériaux de décalque (générés par `tools/unreal/build_materials.py`, aide `rg_materials.py`)

Domaine `MD_DeferredDecal`, `TwoSided` vrai. Mode de mélange DBuffer translucide : Couleur, Normale, Rugosité (`DBM_DBUFFER_COLOR_NORMAL_ROUGHNESS` ou nom 5.8 équivalent, relevé dans les en-têtes `Engine/Source/Runtime/Engine/Classes/Materials/Material.h` et `MaterialShared.h`). Sous Substrate, si les broches héritées ne compilent pas pour un décalque, passer par le nœud de conversion en décalque de Substrate. Le prompt 04 consigne la forme qui marche dans les Acquis.

Station du pixel : paramètre scalaire `BaseStation` avec « Use Custom Primitive Data » (`use_custom_primitive_data` vrai, `primitive_data_index` 0), plus `TexCoord[0].x`. Décalage = `TexCoord[0].y`.

`M_RgRoadDebug` (prompt 04) : paramètre `DebugMode`. Mode 1 : couleur = `lerp((0,9 ; 0,35 ; 0,1), (0,95 ; 0,9 ; 0,2), bande)` avec `bande = fmod(floor(station / 5), 2)`, lignes de 1 m en décalage : `ligne = step(abs(frac(décalage + 0,5) − 0,5), 0,03)`, couleur = `lerp(couleur, 0,02, ligne)` ; opacité 1 ; rugosité 1. Mode 0 : opacité 0.

## Expérience décisive (prompt 04) et replis, dans l'ordre

1. `UProceduralMeshComponent` + décalque DBuffer. Critère : planche `-State gomme -RoadDebug 1`, bandes de 5 m nettes, sans escalier, sur `depart`, `rasant` et `ligne` (contrôle à l'œil).
2. Invisible : mode de décalque GBuffer translucide (`DBM_Translucent`), le reste à l'identique.
3. Toujours invisible : `UStaticMesh` construit à l'exécution (`UStaticMesh::BuildFromMeshDescriptions`, une section par matériau) dans un `UStaticMeshComponent`, mêmes blocs et mêmes données de primitive.
4. Rien ne s'affiche : `Bloqué (décalque maillé invisible : <essais>)`.
