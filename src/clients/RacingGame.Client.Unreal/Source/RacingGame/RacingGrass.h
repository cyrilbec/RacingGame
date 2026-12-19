#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "RacingHostApi.h"
#include "RacingGrass.generated.h"

class ARacingRoadSurface;
class UInstancedStaticMeshComponent;
class UMaterialInstanceDynamic;
class UMaterialInterface;
class UStaticMesh;
class UTexture2D;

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

/** Brins d'herbe autour de la caméra, comme le client Godot (contrat-sols.md, « Herbe ») : touffes posées sur les
 *  triangles d'herbe lus à l'import (tools/unreal/rg_grass.py), par pavés de 6 m dans un rayon de 45 m. Les tirages d'un
 *  pavé viennent de l'hôte (rg_host_grass_chunk). Densité : préréglage de qualité (RacingRender::GrassDensity). */
UCLASS()
class ARacingGrass : public AActor
{
	GENERATED_BODY()

public:
	ARacingGrass();

	/** Maillage d'une touffe (généré par build-materials). */
	UFUNCTION(BlueprintCallable, Category = "RacingGame")
	void SetTuft(UStaticMesh* Mesh);

	/** Rayon (m) et courbe de densité selon la distance (grass.densityByDistance, de 0 au rayon), lus à l'import dans la description de scène. */
	UFUNCTION(BlueprintCallable, Category = "RacingGame")
	void SetLayout(float InRadiusMeters, const TArray<float>& InDensityByDistance);

	/** Pavé, marge de libération, rayon d'ombre (m), points par côté à la densité 1, pente minimale et ordre des points d'un pavé (grass de la description de scène, rien n'est écrit ici). */
	UFUNCTION(BlueprintCallable, Category = "RacingGame")
	void SetPlacement(float InChunkMeters, float InMarginMeters, float InShadowMeters, int32 InPointsPerSide, float InMinUpNormal, const TArray<int32>& InPointOrder);

	/** Ajoute les triangles d'un matériau d'herbe (appelé à l'import) ; renvoie le nombre de triangles gardés. */
	UFUNCTION(BlueprintCallable, Category = "RacingGame")
	int32 AddSurface(UMaterialInterface* BladeMaterial, const TArray<FVector>& Corners, const TArray<FVector2D>& Uvs);

	virtual void BeginPlay() override;
	virtual void Tick(float DeltaSeconds) override;

	/** Matériaux, triangles par pavé et réserve de composants (BeginPlay ; le test l'appelle sans jeu en cours). */
	void Prepare();

	/** Composant d'instances de la réserve ; réserve vide : création (filet), comptée par GetRuntimeCreations. */
	UInstancedStaticMeshComponent* Take();

	/** Composants créés et enregistrés d'avance : pavés dans le rayon (plus marge de libération) x matériaux maximum d'un pavé x tranches. */
	int32 GetPoolTarget() const { return PoolTarget; }
	int32 GetPoolSize() const { return Pool.Num(); }
	/** Créations hors chargement (filet de Take) : 0 tant que la réserve suffit. */
	int32 GetRuntimeCreations() const { return RuntimeCreations; }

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
	void SetDensity(float Density);
	void Release(const FVector2f& At);
	void Build(const FVector2f& At);
	void Refresh(const FVector2f& At);
	/** Pose les touffes d'un pavé ; faux sans les tirages de l'hôte (pavé réessayé à une image suivante). */
	bool Fill(const FIntPoint& Cell, FRacingGrassChunk& Chunk);
	void Recycle(FRacingGrassChunk& Chunk);
	UInstancedStaticMeshComponent* MakeComponent();
	/** Pavés simultanément vivants au plus : ceux dont la distance à la caméra est au plus rayon + marge, pour la pire position dans un pavé. */
	int32 MaxChunksInReach() const;
	void Prewarm();

	UPROPERTY()
	float RadiusMeters = 80.f;

	/** Courbe de densité publiée par l'hôte (0 à 1), échantillons réguliers de 0 à RadiusMeters ; interpolée linéairement. */
	UPROPERTY()
	TArray<float> DensityByDistance;

	/** Texture R32F de cette courbe, lue par le matériau des brins (DensityTable). */
	UPROPERTY(Transient)
	TObjectPtr<UTexture2D> DensityTexture;

	float DensityAt(float Distance) const;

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

	/** Ordre mélangé des points d'un pavé, publié par la description : tout préfixe couvre le pavé uniformément. */
	UPROPERTY()
	TArray<int32> PointOrder;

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

	int32 PoolTarget = 0;
	int32 RuntimeCreations = 0;
	/** Vrai une fois la réserve remplie : toute création ensuite est une création en course. */
	bool bPoolReady = false;
	/** Matériaux distincts au plus dans un pavé (triangles de la carte). */
	int32 MaxSurfacesPerCell = 0;

	TArray<FTriangle> Triangles;
	TMap<FIntPoint, TArray<int32>> Cells;
	TMap<FIntPoint, FRacingGrassChunk> Live;
	/** Tirages du pavé en cours (rg_host_grass_chunk). */
	TArray<rg_grass_point_view> Draws;
	TArray<FVector3f> Points;
	TArray<FVector2f> PointUvs;
	TArray<int32> SurfaceAt;
	float CurrentDensity = -1.f;
	/** Points retenus par pavé à la densité courante : préfixe de PointOrder. */
	int32 UsedPoints = 0;
};
