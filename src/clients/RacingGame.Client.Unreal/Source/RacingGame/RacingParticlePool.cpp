#include "RacingGameStrict.h"
#include "RacingParticlePool.h"
#include "RacingRenderQuality.h"
#include "Components/InstancedStaticMeshComponent.h"

namespace
{
	constexpr int32 ParticleFloats = 8;
	constexpr float GravityZ = -980.f;   // cm/s²
}

FVector3f RacingParticles::Position(const FVector3f& Origin, const FVector3f& Velocity, float Drag, float Age)
{
	const FVector3f Gravity(0.f, 0.f, GravityZ);
	if (Drag <= 1e-4f) return Origin + Velocity * Age + Gravity * (0.5f * Age * Age);
	const float Travel = (1.f - FMath::Exp(-Drag * Age)) / Drag;
	return Origin + Velocity * Travel + Gravity * (Age / Drag - Travel / Drag);
}

void FRacingParticlePool::Init(UInstancedStaticMeshComponent* Ism, int32 Capacity)
{
	Component = Ism;
	Count = Ism ? FMath::Max(0, Capacity) : 0;
	Next = 0;
	bDirty = false;
	if (Count == 0) return;
	Ism->ClearInstances();
	Ism->SetNumCustomDataFloats(ParticleFloats);
	TArray<FTransform> Transforms;
	Transforms.Init(FTransform::Identity, Count);
	Ism->AddInstances(Transforms, false, false);   // données à zéro : Life = 0
	Ism->MarkRenderStateDirty();
}

void FRacingParticlePool::Emit(const FRacingParticle& P)
{
	UInstancedStaticMeshComponent* Ism = Component.Get();
	if (!Ism || Count == 0) return;
	Ism->SetCustomData(Next, MakeArrayView(reinterpret_cast<const float*>(&P), ParticleFloats));
	Next = (Next + 1) % Count;
	bDirty = true;
}

void FRacingParticlePool::Flush()
{
	if (!bDirty) return;
	bDirty = false;
	if (UInstancedStaticMeshComponent* Ism = Component.Get()) RacingRender::PushInstanceChanges(*Ism, false);
}
