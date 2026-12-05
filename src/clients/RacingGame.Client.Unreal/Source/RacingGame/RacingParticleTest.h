#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "RacingParticlePool.h"
#include "RacingParticleTest.generated.h"

class UInstancedStaticMeshComponent;

/** Essai du bassin de particules (-rgparticletest=1) : fontaine de 1 000 particules par seconde devant la caméra. */
UCLASS()
class ARacingParticleTest : public AActor
{
	GENERATED_BODY()
public:
	ARacingParticleTest();

	/** La ligne de commande porte -rgparticletest=1. */
	static bool IsRequested();

	virtual void BeginPlay() override;
	virtual void Tick(float DeltaSeconds) override;

private:
	UPROPERTY() TObjectPtr<UInstancedStaticMeshComponent> Quads;

	FRacingParticlePool Pool;
	FRandomStream Random{ 51 };
	float Pending = 0.f;
};
