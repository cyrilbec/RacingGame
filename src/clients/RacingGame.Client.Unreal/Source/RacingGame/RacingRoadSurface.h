#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "RacingRoadSurface.generated.h"

class UMaterialInstanceDynamic;
class UProceduralMeshComponent;

/** Calque de route : décalques maillés sur le maillage de la superposition de l'hôte, par blocs de 64 m (contrat-calque.md). */
UCLASS()
class ARacingRoadSurface : public AActor
{
	GENERATED_BODY()
public:
	ARacingRoadSurface();

protected:
	virtual void BeginPlay() override;
	virtual void Tick(float DeltaSeconds) override;

private:
	void Build(const struct rg_road_overlay_info& Info);

	UPROPERTY() TArray<TObjectPtr<UProceduralMeshComponent>> Chunks;
	// Trois instances partagées par tous les blocs : sections 0 (couleur), 1 (surface), 2 (normale).
	UPROPERTY() TObjectPtr<UMaterialInstanceDynamic> MaterialColor;
	UPROPERTY() TObjectPtr<UMaterialInstanceDynamic> MaterialSurface;
	UPROPERTY() TObjectPtr<UMaterialInstanceDynamic> MaterialNormal;
};
