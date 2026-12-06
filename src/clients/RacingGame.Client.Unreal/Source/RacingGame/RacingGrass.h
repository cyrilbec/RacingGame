#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "RacingGrass.generated.h"

class ARacingRoadSurface;
class UInstancedStaticMeshComponent;
class UMaterialInstanceDynamic;
class UMaterialInterface;
class UStaticMesh;

/** Triangles d'un matériau d'herbe de la spéciale, repère monde Unreal (cm), trois coins par triangle. */
USTRUCT()
struct FRacingGrassSurface
{
	GENERATED_BODY()

	UPROPERTY()
	TObjectPtr<UMaterialInterface> Material;

	UPROPERTY()
	TArray<FVector3f> Corners;

	UPROPERTY()
	TArray<FVector2f> Uvs;
};

/** Pavé vivant : composants d'instances d'un pavé de 6 m, un par matériau et par tranche de rang. */
struct FRacingGrassChunk
{
	struct FPart
	{
		UInstancedStaticMeshComponent* Component = nullptr;
		int32 Band = 0;
	};

	TArray<FPart> Parts;
};

/** Brins d'herbe autour de la caméra, portage de GrassBlades.cs (contrat-sols.md, « Herbe ») : touffes posées sur les
 *  triangles d'herbe lus à l'import (tools/unreal/rg_grass.py), par pavés de 6 m dans un rayon de 45 m. La disposition
 *  ne dépend que de la position. Densité : préréglage de qualité (RacingRender::GrassDensity). */
UCLASS()
class ARacingGrass : public AActor
{
	GENERATED_BODY()

public:
	ARacingGrass();

	/** Maillage d'une touffe (généré par build-materials). */
	UFUNCTION(BlueprintCallable, Category = "RacingGame")
	void SetTuft(UStaticMesh* Mesh);

	/** Rayon, densités pleine et clairsemée (m) et densité lointaine, lus à l'import dans la description de scène (herbe). */
	UFUNCTION(BlueprintCallable, Category = "RacingGame")
	void SetLayout(float InRadiusMeters, float InFullDensityMeters, float InSparseDensityMeters, float InFarDensity);

	/** Pavé, marge de libération, rayon d'ombre (m), points par côté à la densité 1, pente minimale et paramètres du hachage (7 entiers : grass de la description de scène, rien n'est écrit ici). */
	UFUNCTION(BlueprintCallable, Category = "RacingGame")
	void SetPlacement(float InChunkMeters, float InMarginMeters, float InShadowMeters, int32 InPointsPerSide, float InMinUpNormal, const TArray<int32>& InHashParameters);

	/** Ajoute les triangles d'un matériau d'herbe (appelé à l'import) ; renvoie le nombre de triangles gardés. */
	UFUNCTION(BlueprintCallable, Category = "RacingGame")
	int32 AddSurface(UMaterialInterface* BladeMaterial, const TArray<FVector>& Corners, const TArray<FVector2D>& Uvs);

	virtual void BeginPlay() override;
	virtual void Tick(float DeltaSeconds) override;

private:
	/** Triangle en repère Godot (m) : X = Y Unreal, Y = hauteur, Z = -X Unreal ; le placement reste celui de Godot. */
	struct FTriangle
	{
		FVector3f A, B, C;
		FVector2f UvA, UvB, UvC;
		int32 Surface = 0;
	};

	FIntPoint CellOf(float X, float Z) const;
	float DistanceTo(const FIntPoint& Cell, const FVector2f& At) const;
	float Hash(int32 X, int32 Z, int32 Salt) const;
	void SetDensity(float Density);
	void Release(const FVector2f& At);
	void Build(const FVector2f& At);
	void Refresh(const FVector2f& At);
	void Fill(const FIntPoint& Cell, FRacingGrassChunk& Chunk);
	void Recycle(FRacingGrassChunk& Chunk);
	UInstancedStaticMeshComponent* Take();

	UPROPERTY()
	float RadiusMeters = 80.f;

	UPROPERTY()
	float FullDensityMeters = 9.f;

	UPROPERTY()
	float ThinDensityMeters = 40.f;

	UPROPERTY()
	float FarDensity = 0.25f;

	/** Placement décrit par l'hôte (SetPlacement) ; 0 tant que l'import ne l'a pas posé. */
	UPROPERTY()
	float ChunkMeters = 0.f;

	UPROPERTY()
	float ReleaseMarginMeters = 0.f;

	UPROPERTY()
	float ShadowMeters = 0.f;

	UPROPERTY()
	int32 FullPointsPerSide = 0;

	UPROPERTY()
	float MinUpNormal = 0.f;

	UPROPERTY()
	TArray<int32> HashParameters;

	UPROPERTY()
	TObjectPtr<UStaticMesh> Tuft;

	UPROPERTY()
	TArray<FRacingGrassSurface> Surfaces;

	UPROPERTY(Transient)
	TArray<TObjectPtr<UMaterialInstanceDynamic>> Materials;
	/** Calque de route : porte les champs d'herbe écrasée de l'hôte. */
	TWeakObjectPtr<ARacingRoadSurface> RoadSurface;

	UPROPERTY(Transient)
	TArray<TObjectPtr<UInstancedStaticMeshComponent>> Pool;

	TArray<FTriangle> Triangles;
	TMap<FIntPoint, TArray<int32>> Cells;
	TMap<FIntPoint, FRacingGrassChunk> Live;
	TArray<int32> Order;
	TArray<FVector3f> Points;
	TArray<FVector2f> PointUvs;
	TArray<int32> SurfaceAt;
	float CurrentDensity = -1.f;
	int32 PointsPerSide = 0;
};
