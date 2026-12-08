#include "RacingGameStrict.h"
#include "RacingTracksideScatter.h"
#include "RacingRender.h"
#include "RacingRenderQuality.h"
#include "RacingRenderSettings.h"
#include "Components/HierarchicalInstancedStaticMeshComponent.h"
#include "Components/SceneComponent.h"
#include "Engine/StaticMesh.h"
#include "Engine/World.h"
#include "EngineUtils.h"
#include "rg_host.h"

ARacingTracksideScatter::ARacingTracksideScatter()
{
	PrimaryActorTick.bCanEverTick = false;
	USceneComponent* Root = CreateDefaultSubobject<USceneComponent>(TEXT("Racine"));
	Root->SetMobility(EComponentMobility::Static);
	SetRootComponent(Root);
}

int32 ARacingTracksideScatter::AddTier(FName ComponentName, UStaticMesh* Mesh, const TArray<FTransform>& Transforms, int32 Tier)
{
	if (!Mesh) return 0;
	UHierarchicalInstancedStaticMeshComponent* Rocks = NewObject<UHierarchicalInstancedStaticMeshComponent>(this, ComponentName, RF_Transactional);
	Rocks->SetMobility(EComponentMobility::Static);
	Rocks->SetStaticMesh(Mesh);
	Rocks->SetCollisionEnabled(ECollisionEnabled::NoCollision);
	Rocks->SetCastShadow(true);
	Rocks->ComponentTags.Add(RacingRender::ScatterTierTag(Tier));
	Rocks->SetupAttachment(GetRootComponent());
	AddInstanceComponent(Rocks);
	Rocks->RegisterComponent();
	Rocks->AddInstances(Transforms, false, true);
	return Rocks->GetInstanceCount();
}

void ARacingTracksideScatter::BeginPlay()
{
	Super::BeginPlay();
	// Le réglage a pu être appliqué avant l'existence de l'acteur : on le relit.
	RacingRender::ApplyScatter(RG_HOST_RENDER_SETTING_UNREAL_TRACKSIDE_SCATTER, RacingRender::Setting(RG_HOST_RENDER_SETTING_UNREAL_TRACKSIDE_SCATTER), GetWorld());
}

namespace RacingRender
{
	FName ScatterTierTag(int32 Tier)
	{
		return FName(*FString::Printf(TEXT("RgScatterTier%d"), Tier));
	}

	int32 ScatterVisibleTiers(int32 Value)
	{
		if (Value < 0) return FMath::Clamp(CurrentQuality(), 0, 3);
		return FMath::Clamp(Value / 50, 0, 3);
	}

	void ApplyScatter(int32 Setting, int32 Value, UWorld* World)
	{
		if (Setting != RG_HOST_RENDER_SETTING_UNREAL_TRACKSIDE_SCATTER || !World) return;
		const int32 Visible = ScatterVisibleTiers(Value);
		for (TActorIterator<ARacingTracksideScatter> It(World); It; ++It)
		{
			TArray<UHierarchicalInstancedStaticMeshComponent*> Components;
			It->GetComponents<UHierarchicalInstancedStaticMeshComponent>(Components);
			for (UHierarchicalInstancedStaticMeshComponent* Component : Components)
				for (int32 Tier = 1; Tier <= 3; ++Tier)
					if (Component->ComponentHasTag(ScatterTierTag(Tier))) Component->SetVisibility(Tier <= Visible, false);
		}
	}
}
