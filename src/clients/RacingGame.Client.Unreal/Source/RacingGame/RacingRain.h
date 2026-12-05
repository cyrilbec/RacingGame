#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "RacingParticlePool.h"
#include "RacingRain.generated.h"

class ARacingEnvironment;
class UInstancedStaticMeshComponent;
class UMaterialInstanceDynamic;

/** Gouttes de pluie : particules sans état dans une boîte de 40 m qui suit la caméra (plan 51, contrat-effets.md, « Gouttes »). */
UCLASS()
class ARacingRain : public AActor
{
	GENERATED_BODY()
public:
	ARacingRain();

	void SetEnvironment(ARacingEnvironment* InEnv) { Env = InEnv; }

	virtual void BeginPlay() override;
	virtual void Tick(float DeltaSeconds) override;

private:
	/** Goutte d'âge Age (s) : à mi-vie, elle est tirée uniformément dans la boîte centrée sur la caméra. */
	void EmitDrop(const FVector& Camera, const FVector& CameraVelocity, float Life, float Age, float Now);
	void PushCarBox();

	UPROPERTY() TObjectPtr<UInstancedStaticMeshComponent> Drops;
	UPROPERTY() TObjectPtr<UMaterialInstanceDynamic> Material;
	UPROPERTY() TObjectPtr<ARacingEnvironment> Env;

	FRacingParticlePool Pool;
	FRandomStream Random{ 5102 };
	FVector LastCamera = FVector::ZeroVector;
	float Pending = 0.f;
	int32 Capacity = 0;
	int32 LastActive = 0;
	bool bHasCamera = false;
};
