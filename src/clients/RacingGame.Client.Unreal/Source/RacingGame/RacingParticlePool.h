#pragma once

#include "CoreMinimal.h"

class UInstancedStaticMeshComponent;

/** Particule sans état : 8 flottants de données par instance (docs/plans/archives/51-unreal-pluie/contrat-particules.md). */
struct FRacingParticle
{
	FVector3f Origin = FVector3f::ZeroVector;     // cm, monde
	FVector3f Velocity = FVector3f::ZeroVector;   // cm/s
	float BirthTime = 0.f;                        // s, temps du monde (horloge du nœud Time du matériau)
	float Life = 0.f;                             // s
};
static_assert(sizeof(FRacingParticle) == 8 * sizeof(float), "FRacingParticle : 8 flottants");

namespace RacingParticles
{
	/** Miroir C++ de MF_RgParticle (tools/unreal/rg_particles.py) : position (cm) à l'âge Age (s), traînée Drag (1/s). */
	RACINGGAME_API FVector3f Position(const FVector3f& Origin, const FVector3f& Velocity, float Drag, float Age);
}

/** Bassin en anneau sur un composant instancié : le mouvement est entièrement calculé par le matériau. */
class RACINGGAME_API FRacingParticlePool
{
public:
	/** Crée Capacity instances une fois, invisibles (Life = 0). Le composant doit porter SM_RgQuad. */
	void Init(UInstancedStaticMeshComponent* Ism, int32 Capacity);
	/** Écrit l'emplacement suivant de l'anneau. */
	void Emit(const FRacingParticle& P);
	/** À appeler une fois par image : ne marque l'état de rendu que s'il y a eu des émissions. */
	void Flush();

private:
	TWeakObjectPtr<UInstancedStaticMeshComponent> Component;
	int32 Count = 0;
	int32 Next = 0;
	bool bDirty = false;
};
