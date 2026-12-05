#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "RacingParticlePool.h"
#include "RacingHostApi.h"
#include "RacingSpray.generated.h"

class ARacingCarPawn;
class URacingHostSubsystem;
class UInstancedStaticMeshComponent;
class UMaterialInstanceDynamic;

/**
 * Eau projetée par toutes les voitures (SprayView.cs) (plan 51, contrat-effets.md, « Gerbes » et « Brume ») : arc et jet par roue
 * en particules sans état, brume en une instance par bouffée publiée. Débits et bouffées viennent de l'hôte : aucune masse n'est calculée ici.
 */
UCLASS()
class ARacingSpray : public AActor
{
	GENERATED_BODY()
public:
	ARacingSpray();

	/** Forçage de capture : débit d'arc et de jet de chaque roue du joueur (kg/s), à une vitesse fictive ; NaN = pas de forçage. */
	void SetForcedFlow(float KgPerS) { ForcedKgPerS = KgPerS; }

	virtual void BeginPlay() override;
	virtual void Tick(float DeltaSeconds) override;

private:
	/** Repère d'une voiture : roues (point de contact, cm ; rayon, cm), axes unitaires, vitesse (m/s). */
	struct FCarFrame
	{
		FVector Contact[4];
		float RadiusCm = 35.f;
		FVector Forward = FVector::ForwardVector, Right = FVector::RightVector, Up = FVector::UpVector;
		FVector VelocityMps = FVector::ZeroVector;
		FVector ObserverMps = FVector::ZeroVector;   // retirée des vitesses émises (forçage : voiture à l'arrêt vue comme roulant)
	};

	bool CarFrame(int32 Car, const rg_frame_view& View, const ARacingCarPawn& Pawn, FCarFrame& Out) const;
	void EmitCar(int32 Car, const FCarFrame& Frame, const rg_spray_car_view& Flow, float Dt, float Now);
	void Emit(FRacingParticlePool& Pool, const FVector& OriginCm, const FVector& VelocityMps, const FVector& ObserverMps, float LifeS, float Now);
	void PresentMist(const rg_frame_view& View, const FVector& Camera);
	void PresentForcedMist(const ARacingCarPawn& Pawn, const FVector& Camera);
	void SetPuff(int32 Index, const FVector& PositionCm, float RadiusM, float OpticalDepth, const FVector& Camera);
	void HideMist(int32 From);
	void ResetState();
	/** Boîte de la carrosserie sans eau en vue intérieure ; nulle en vue extérieure. */
	void PushCabinBox(const ARacingCarPawn& Pawn, bool bInterior);

	UPROPERTY() TObjectPtr<UInstancedStaticMeshComponent> Bow;
	UPROPERTY() TObjectPtr<UInstancedStaticMeshComponent> Jet;
	UPROPERTY() TObjectPtr<UInstancedStaticMeshComponent> Mist;
	UPROPERTY() TArray<TObjectPtr<UMaterialInstanceDynamic>> Materials;

	FRacingParticlePool BowPool, JetPool;
	FRandomStream Random{ 40 };
	float BowMass[32 * 4] = {}, JetMass[32 * 4] = {};
	int32 SprayCapacity = 0, MistCapacity = 0, MistShown = 0;
	int64 LastTick = 0;
	float ForcedKgPerS = NAN;
	bool bMistDirty = false;
	bool bReported = false;
};
