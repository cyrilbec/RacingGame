#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "RacingGroundFields.h"
#include "RacingRoadTextures.h"
#include "rg_host.h"
#include "RacingRoadSurface.generated.h"

class UMaterialInstanceDynamic;
class UProceduralMeshComponent;
class UTexture2D;
struct rg_frame_view;

/** Calque de route : décalques maillés sur le maillage de la superposition de l'hôte, par blocs de 64 m (contrat-calque.md). */
UCLASS()
class ARacingRoadSurface : public AActor
{
	GENERATED_BODY()
public:
	ARacingRoadSurface();

	/** Herbe écrasée et ornières de l'hôte (textures relues par révision) ; lues par les brins d'herbe. */
	const FRacingGroundFields& GetFields() const { return Fields; }
	/** Matériaux de sol (M_RgGroundSimple) devenus dynamiques pour recevoir les champs (essais). */
	int32 NumGroundMaterials() const { return GroundMaterials.Num(); }

protected:
	virtual void BeginPlay() override;
	virtual void Tick(float DeltaSeconds) override;

private:
	void Build(const rg_road_overlay_info& Info);
	void WriteParameters(const rg_frame_view& View);
	/** Remplace, une fois, les matériaux M_RgGroundSimple des maillages du niveau par des instances dynamiques (les champs de sol s'y posent). */
	void BindGround();

	UPROPERTY() TArray<TObjectPtr<UProceduralMeshComponent>> Chunks;
	// Trois instances partagées par tous les blocs : sections 0 (couleur), 1 (surface), 2 (normale).
	UPROPERTY() TObjectPtr<UMaterialInstanceDynamic> MaterialColor;
	UPROPERTY() TObjectPtr<UMaterialInstanceDynamic> MaterialSurface;
	UPROPERTY() TObjectPtr<UMaterialInstanceDynamic> MaterialNormal;
	// Textures tenues ici (ramasse-miettes) ; la noire remplace une texture absente.
	UPROPERTY() TObjectPtr<UTexture2D> RubberTexture;
	UPROPERTY() TObjectPtr<UTexture2D> WaterTexture;
	UPROPERTY() TObjectPtr<UTexture2D> BlackTexture;
	UPROPERTY() TObjectPtr<UTexture2D> GrassFieldTexture;
	UPROPERTY() TObjectPtr<UTexture2D> RutFieldTexture;
	UPROPERTY() TArray<TObjectPtr<UMaterialInstanceDynamic>> GroundMaterials;

	FRacingRoadTextures Textures;
	FRacingGroundFields Fields;
	bool bGroundBound = false;
	rg_road_overlay_info Overlay{};   // scalaires seulement : les pointeurs ne servent pas après Build
	bool bBuilt = false;
	int32 DebugMode = 0;
};
