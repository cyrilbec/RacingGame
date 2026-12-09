#include "RacingGameStrict.h"
#include "RacingWildlife.h"
#include "RacingHostSubsystem.h"
#include "RacingRenderQuality.h"
#include "Components/InstancedStaticMeshComponent.h"
#include "Components/SceneComponent.h"
#include "Engine/GameInstance.h"
#include "Engine/StaticMesh.h"
#include "HAL/IConsoleManager.h"

namespace
{
	TAutoConsoleVariable<int32> CVarBirds(TEXT("rg.Birds"), 1,
		TEXT("Oiseaux de la piste : 1 actif (defaut), 0 coupe (aucun composant dessine, aucune lecture de l'hote)."), ECVF_Default);

	constexpr int32 CustomFloats = 3;   // phase de battement, amplitude, tete (BirdInstanceView)
}

ARacingWildlife::ARacingWildlife()
{
	PrimaryActorTick.bCanEverTick = true;
	USceneComponent* Root = CreateDefaultSubobject<USceneComponent>(TEXT("Racine"));
	SetRootComponent(Root);
}

bool ARacingWildlife::EffectOn()
{
	return CVarBirds.GetValueOnGameThread() != 0;
}

FQuat ARacingWildlife::MeshCorrection()
{
	// Comme les maillages des vehicules importes : lacet de 90 degres sur le repere de l'import (bec vers -Y) pour viser +X.
	return FQuat(FVector::UpVector, UE_HALF_PI);
}

FTransform ARacingWildlife::InstanceTransform(const rg_bird& Bird)
{
	FQuat Rotation(Bird.orientation.x, Bird.orientation.y, Bird.orientation.z, Bird.orientation.w);
	if (Rotation.SizeSquared() < 1e-12) Rotation = FQuat::Identity;
	return FTransform(Rotation.GetNormalized() * MeshCorrection(), FVector(Bird.position.x, Bird.position.y, Bird.position.z), FVector(Bird.scale));
}

int32 ARacingWildlife::AddSpecies(int32 Species, UStaticMesh* GroundLod0, UStaticMesh* GroundLod1, UStaticMesh* FlyLod0, UStaticMesh* FlyLod1)
{
	if (Species < 0 || Species > 255) return 0;
	UStaticMesh* const Meshes[4] = { GroundLod0, GroundLod1, FlyLod0, FlyLod1 };   // ordre de GroupIndex : maillage (posé, vol) puis niveau de détail
	if (Groups.Num() < GroupIndex(Species, 1, 1) + 1) Groups.SetNumZeroed(GroupIndex(Species, 1, 1) + 1);
	int32 Created = 0;
	for (int32 Mesh = 0; Mesh < 2; ++Mesh)
		for (int32 Lod = 0; Lod < 2; ++Lod)
		{
			UStaticMesh* Model = Meshes[Mesh * 2 + Lod];
			if (!Model) continue;
			UInstancedStaticMeshComponent* Component = NewObject<UInstancedStaticMeshComponent>(
				this, *FString::Printf(TEXT("Birds_%d_%d_%d"), Species, Mesh, Lod), RF_Transactional);
			Component->SetMobility(EComponentMobility::Movable);
			Component->SetStaticMesh(Model);
			Component->SetCollisionEnabled(ECollisionEnabled::NoCollision);
			Component->NumCustomDataFloats = CustomFloats;
			// Ombre du seul groupe BirdShadowMesh / BirdShadowLod (contrat-rendu.md).
			Component->SetCastShadow(Mesh == RG_BIRD_SHADOW_MESH && Lod == RG_BIRD_SHADOW_LOD);
			Component->bCastDynamicShadow = Component->CastShadow;
			Component->bAffectDistanceFieldLighting = false;
			Component->bUseAsOccluder = false;
			Component->SetupAttachment(GetRootComponent());
			AddInstanceComponent(Component);
			Component->RegisterComponent();
			Component->PreAllocateInstancesMemory(RG_BIRD_CAPACITY);
			Groups[GroupIndex(Species, Mesh, Lod)] = Component;
			++Created;
		}
	return Created;
}

int32 ARacingWildlife::GroupCount() const
{
	int32 Count = 0;
	for (const TObjectPtr<UInstancedStaticMeshComponent>& Component : Groups) Count += Component ? 1 : 0;
	return Count;
}

int32 ARacingWildlife::VisibleInstances(int32 Species, int32 Mesh, int32 Lod) const
{
	const int32 Index = GroupIndex(Species, Mesh, Lod);
	return Groups.IsValidIndex(Index) && Groups[Index] ? Groups[Index]->GetInstanceCount() : 0;
}

void ARacingWildlife::ApplyGroup(UInstancedStaticMeshComponent* Component, const TArray<FTransform>& New, const TArray<float>& Data)
{
	const int32 Wanted = New.Num();
	const int32 Current = Component->GetInstanceCount();
	if (Wanted == 0 && Current == 0) return;
	const int32 Common = FMath::Min(Wanted, Current);
	if (Common > 0) Component->BatchUpdateInstancesTransforms(0, TArrayView<const FTransform>(New.GetData(), Common), true, false, false);
	if (Wanted > Current)
	{
		TArray<FTransform> Added(New.GetData() + Current, Wanted - Current);
		Component->AddInstances(Added, false, true, false);
	}
	else if (Wanted < Current)
	{
		TArray<int32> Removed;
		Removed.Reserve(Current - Wanted);
		for (int32 I = Wanted; I < Current; ++I) Removed.Add(I);
		Component->RemoveInstances(Removed);
	}
	for (int32 I = 0; I < Wanted; ++I) Component->SetCustomData(I, TConstArrayView<float>(Data.GetData() + I * CustomFloats, CustomFloats), false);
	// Les oiseaux se déplacent : les bornes suivent, sans recréer l'état de rendu.
	Component->UpdateBounds();
	Component->MarkRenderTransformDirty();
	RacingRender::PushInstanceChanges(*Component, Wanted != Current);
}

void ARacingWildlife::ApplyBirds(TConstArrayView<rg_bird> Birds)
{
	const int32 GroupTotal = Groups.Num();
	Transforms.SetNum(GroupTotal);
	CustomData.SetNum(GroupTotal);
	for (int32 G = 0; G < GroupTotal; ++G)
	{
		Transforms[G].Reset();
		CustomData[G].Reset();
	}
	for (const rg_bird& Bird : Birds)
	{
		const int32 Index = GroupIndex(Bird.species, Bird.mesh & 1, Bird.lod & 1);
		if (!Groups.IsValidIndex(Index) || !Groups[Index]) continue;   // espèce ou niveau de détail sans modèle : ignoré
		Transforms[Index].Add(InstanceTransform(Bird));
		CustomData[Index].Add(Bird.flap_phase01);
		CustomData[Index].Add(Bird.flap_amplitude01);
		CustomData[Index].Add(Bird.head01);
	}
	for (int32 G = 0; G < GroupTotal; ++G)
		if (Groups[G]) ApplyGroup(Groups[G], Transforms[G], CustomData[G]);
}

void ARacingWildlife::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	const bool bOn = EffectOn();
	if (bOn != bShown)
	{
		bShown = bOn;
		SetActorHiddenInGame(!bOn);
		if (!bOn) ApplyBirds(TConstArrayView<rg_bird>());   // retire les instances : plus rien a dessiner
	}
	if (!bOn || Groups.IsEmpty()) return;
	const UWorld* World = GetWorld();
	const UGameInstance* Instance = World ? World->GetGameInstance() : nullptr;
	const URacingHostSubsystem* Host = Instance ? Instance->GetSubsystem<URacingHostSubsystem>() : nullptr;
	if (!Host) return;
	Host->CopyBirds(Frame);
	ApplyBirds(Frame);
}
