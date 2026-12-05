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
 * poussière et débris en particules sans état. Les masses cumulées viennent de l'hôte : seule leur différence depuis l'image
 * précédente devient des particules (EmissionParticleBudget.cs).
 */
UCLASS()
class ARacingTireEmissions : public AActor
{
	GENERATED_BODY()
public:
	ARacingTireEmissions();

	/** Forçage de capture : débit de fumée de chaque roue (kg/s), à l'arrêt ; NaN = pas de forçage. */
	void SetForcedSmoke(float KgPerS) { ForcedSmokeKgPerS = KgPerS; }

	virtual void BeginPlay() override;
	virtual void Tick(float DeltaSeconds) override;

private:
	enum EKind { SmokeKind, SteamKind, DustKind, DebrisKind, KindCount };

	/** Compteur cumulé → particules entières (EmissionParticleBudget.Take). */
	struct FBudget
	{
		double Reference = 0.0, Remainder = 0.0;
		bool bHasReference = false;
		int32 Take(double CounterKg, double ParticleKg);
	};

	void Emit(EKind Kind, const FVector& OriginM, const FVector& VelocityMps, float LifeS, float Now);
	/** Émissions d'une roue : ContactCm = point de contact (cm), Forward = axe avant unitaire de la voiture. */
	void EmitWheel(int32 Wheel, const rg_tire_emission_view& Emission, const FVector& ContactCm, const FVector& Forward, float Now);
	void PushCabinBox(const ARacingCarPawn& Pawn, bool bInterior);
	void ResetState();

	UPROPERTY() TObjectPtr<UInstancedStaticMeshComponent> Parts[KindCount];
	UPROPERTY() TArray<TObjectPtr<UMaterialInstanceDynamic>> Materials;

	FRacingParticlePool Pools[KindCount];
	FBudget Budgets[4][KindCount];
	double ForcedKg[4] = {};   // compteur de fumée forcée, cumulé comme celui de l'hôte
	FRandomStream Random{ 51 };
	int32 Capacity = 0;
	int64 LastTick = 0;
	float ForcedSmokeKgPerS = NAN;
	bool bReported = false;
};
