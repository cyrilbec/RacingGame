#include "RacingGameStrict.h"
#include "RacingTrackside.h"
#include "Components/HierarchicalInstancedStaticMeshComponent.h"
#include "Components/SceneComponent.h"
#include "Engine/StaticMesh.h"
#include "HAL/IConsoleManager.h"

namespace
{
	TAutoConsoleVariable<int32> CVarTrackside(TEXT("rg.Trackside"), 1,
		TEXT("Objets de bord de piste (pneus, glissieres, poteaux, public) : 1 actif (defaut), 0 coupe."), ECVF_Default);
}

ARacingTrackside::ARacingTrackside()
{
	PrimaryActorTick.bCanEverTick = true;
	USceneComponent* Root = CreateDefaultSubobject<USceneComponent>(TEXT("Racine"));
	Root->SetMobility(EComponentMobility::Static);
	SetRootComponent(Root);
}

bool ARacingTrackside::EffectOn()
{
	return CVarTrackside.GetValueOnGameThread() != 0;
}

int32 ARacingTrackside::AddAsset(FName ComponentName, UStaticMesh* Mesh, const TArray<FTransform>& Transforms)
{
	if (!Mesh) return 0;
	UHierarchicalInstancedStaticMeshComponent* Objects = NewObject<UHierarchicalInstancedStaticMeshComponent>(this, ComponentName, RF_Transactional);
	Objects->SetMobility(EComponentMobility::Static);
	Objects->SetStaticMesh(Mesh);
	Objects->SetCollisionEnabled(ECollisionEnabled::NoCollision);
	Objects->SetupAttachment(GetRootComponent());
	AddInstanceComponent(Objects);
	Objects->RegisterComponent();
	Objects->AddInstances(Transforms, false, true);
	return Objects->GetInstanceCount();
}

void ARacingTrackside::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	const bool bOn = EffectOn();
	if (bOn == bShown) return;
	bShown = bOn;
	SetActorHiddenInGame(!bOn);
}
