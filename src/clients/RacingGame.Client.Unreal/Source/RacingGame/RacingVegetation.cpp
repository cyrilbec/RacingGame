#include "RacingGameStrict.h"
#include "RacingVegetation.h"
#include "RacingRenderQuality.h"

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
	// Le vent est coupé au-delà (contrat-shader.md, feuilles fondues à 70 m) : 150 m si le vent des arbres est actif, sinon 60 m.
	// Pas d'imposteurs côté Unreal (Nanite) : WindImpostors sans objet.
	// Branches : fondues entre 120 et 180 m, coupure à 180 m si WindBranches est actif.
	Trees->WorldPositionOffsetDisableDistance = RacingRender::EffectActive(RG_HOST_RENDER_EFFECT_WIND_BRANCHES) ? 18000
		: RacingRender::EffectActive(RG_HOST_RENDER_EFFECT_WIND_TREES) ? 15000 : 6000;
	Trees->SetupAttachment(GetRootComponent());
	AddInstanceComponent(Trees);
	Trees->RegisterComponent();
	Trees->AddInstances(Transforms, false, true);
	return Trees->GetInstanceCount();
}
