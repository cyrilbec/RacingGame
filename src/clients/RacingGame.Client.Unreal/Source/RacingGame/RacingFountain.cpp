#include "RacingGameStrict.h"
#include "RacingFountain.h"

#include "Components/InstancedStaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "Materials/MaterialInterface.h"

namespace
{
	// Données d'instance lues par M_RgFountain (tools/unreal/rg_effects_materials.py).
	constexpr int32 FountainFloats = 11;
}

ARacingFountain::ARacingFountain()
{
	Particles = CreateDefaultSubobject<UInstancedStaticMeshComponent>(TEXT("Particules"));
	Particles->SetMobility(EComponentMobility::Static);
	Particles->SetCollisionEnabled(ECollisionEnabled::NoCollision);
	Particles->SetCanEverAffectNavigation(false);
	Particles->SetCastShadow(false);
	Particles->NumCustomDataFloats = FountainFloats;
	SetRootComponent(Particles);
}

void ARacingFountain::Setup(UStaticMesh* Quad, UMaterialInterface* Material, float VisibleCm)
{
	Modify();
	Particles->ClearInstances();
	Particles->SetStaticMesh(Quad);
	Particles->SetMaterial(0, Material);
	Particles->SetCullDistance(VisibleCm);
}

void ARacingFountain::AddParticle(FVector Origin, FVector Velocity, float Phase, float Life, float Size, float Alpha, float Gravity)
{
	const float Data[FountainFloats] = {
		float(Origin.X), float(Origin.Y), float(Origin.Z), float(Velocity.X), float(Velocity.Y), float(Velocity.Z),
		Phase, Life, Size, Alpha, Gravity };
	const int32 Index = Particles->AddInstance(FTransform(Origin), /*bWorldSpace*/ true);
	Particles->SetCustomData(Index, MakeArrayView(Data, FountainFloats), true);
}
