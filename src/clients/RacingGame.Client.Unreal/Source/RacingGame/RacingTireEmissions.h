#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "RacingParticlePool.h"
#include "RacingHostApi.h"
#include "RacingTireEmissions.generated.h"

class ARacingCarPawn;
class UInstancedStaticMeshComponent;
class UMaterialInstanceDynamic;

/**
 * Émissions des pneus du joueur (VehicleTireEmissions.cs) (plan 51, contrat-effets.md, « Émissions des pneus ») : fumée, vapeur,
 * poussière et débris en particules sans état. Les nombres de particules par image (view.effects.spawns) viennent de l'hôte : le client ne calcule aucune masse.
 */
UCLASS()
class ARacingTireEmissions : public AActor
{
	GENERATED_BODY()
public:
	ARacingTireEmissions();

	virtual void BeginPlay() override;
	virtual void Tick(float DeltaSeconds) override;

private:
	enum EKind { SmokeKind, SteamKind, DustKind, DebrisKind, KindCount };

	void Emit(EKind Kind, const FVector& OriginM, const FVector& VelocityMps, float LifeS, float Now);
	/** Émissions d'une roue : ContactCm = point de contact (cm), Forward = axe avant unitaire de la voiture. */
	void EmitWheel(const rg_emission_spawn_view& Spawns, const rg_tire_emission_view& Emission, const FVector& ContactCm, const FVector& Forward, float Now);
	void PushCabinBox(const ARacingCarPawn& Pawn, bool bInterior);
	void ResetState();

	UPROPERTY() TObjectPtr<UInstancedStaticMeshComponent> Parts[KindCount];
	UPROPERTY() TArray<TObjectPtr<UMaterialInstanceDynamic>> Materials;

	FRacingParticlePool Pools[KindCount];
	FRandomStream Random{ 51 };
	int32 Capacity = 0;
	int64 LastTick = 0;
	bool bReported = false;
};
