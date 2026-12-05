#include "RacingVegetation.h"

#include "Components/HierarchicalInstancedStaticMeshComponent.h"
#include "Components/SceneComponent.h"
#include "Engine/StaticMesh.h"

ARacingVegetation::ARacingVegetation()
{
	USceneComponent* Root = CreateDefaultSubobject<USceneComponent>(TEXT("Racine"));
	Root->SetMobility(EComponentMobility::Static);
	SetRootComponent(Root);
}

int32 ARacingVegetation::AddSpecies(FName ComponentName, UStaticMesh* Mesh, const TArray<FTransform>& Transforms)
{
	if (!Mesh) return 0;
	UHierarchicalInstancedStaticMeshComponent* Trees = NewObject<UHierarchicalInstancedStaticMeshComponent>(this, ComponentName, RF_Transactional);
	Trees->SetMobility(EComponentMobility::Static);
	Trees->SetStaticMesh(Mesh);
	Trees->SetCollisionEnabled(ECollisionEnabled::NoCollision);
	// Le vent (3 cm) est invisible au-delà : les arbres lointains restent immobiles et leurs ombres en cache.
	Trees->WorldPositionOffsetDisableDistance = 6000;
	Trees->SetupAttachment(GetRootComponent());
	AddInstanceComponent(Trees);
	Trees->RegisterComponent();
	Trees->AddInstances(Transforms, false, true);
	return Trees->GetInstanceCount();
}
