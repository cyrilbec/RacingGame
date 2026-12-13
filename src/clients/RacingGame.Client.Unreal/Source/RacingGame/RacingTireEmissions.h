#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "RacingNiagaraFeed.h"
#include "RacingHostApi.h"
#include "RacingTireEmissions.generated.h"

/**
 * Émissions des pneus du joueur (plan 81) : l'hôte publie les particules (rg_host_particle_spawns, genres Smoke à Shred, voiture 0) et leur apparence
 * (rg_host_particle_looks) ; ce client les pousse dans NS_RgParticles (FRacingNiagaraFeed). Seule la fumée est retouchée ici (RacingTireSmoke :
 * densité d'émission, vent et sillage) selon les réglages graphiques.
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
	/** Fumée imposée aux roues arrière (-rgtiresmoke=<kg/s par roue>, planche de capture). */
	void AddForcedSmoke(const rg_frame_view& View, float RadiusCm, float DeltaSeconds);

	/** Genres des pneus : Smoke à Shred (les gerbes sont ceux du prompt suivant). */
	static constexpr int32 LastTireKind = 7;
	static constexpr int32 DebrisKind = 11;          // ParticleKind.Debris (contrat-particules.md)
	static constexpr uint8 WorldCar = 255;           // Car = 255 : émetteur monde, ni voiture ni roue

	FRacingNiagaraFeed Feed;
	float ForcedKgPerSecond = 0.f;
	float ForcedPending = 0.f;
	uint32 ForcedSeed = 0;
	TArray<rg_particle_spawn> Received;   // réservé une fois à RG_PARTICLE_SPAWN_CAPACITY
	TArray<rg_particle_spawn> Tires;
};
