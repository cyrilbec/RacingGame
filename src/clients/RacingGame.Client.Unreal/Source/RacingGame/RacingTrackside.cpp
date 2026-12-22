#include "RacingGameStrict.h"
#include "RacingTrackside.h"
#include "rg_host.h"
#include "RacingRender.h"
#include "RacingRenderSettings.h"
#include "Components/HierarchicalInstancedStaticMeshComponent.h"
#include "Components/SceneComponent.h"
#include "Engine/StaticMesh.h"
#include "HAL/IConsoleManager.h"
#include "EngineUtils.h"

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

namespace RacingRender
{
	int32 TracksideSmallCullCm()
	{
		const int32 Meters = Setting(RG_HOST_RENDER_SETTING_TRACKSIDE_DISTANCE);
		return Meters > 0 ? Meters * 100 : 6000;
	}

	int32 TracksideFarCullCm()
	{
		// Limite d'affichage des pneus, rails et mobilier (m, décidée par l'hôte) ; 0 ou absent : sans limite.
		const int32 Meters = Setting(RG_HOST_RENDER_SETTING_TRACKSIDE_FAR_LIMIT);
		return Meters > 0 ? Meters * 100 : 0;
	}

	void ApplyTracksideDistance(UWorld* World)
	{
		if (!World) return;
		// Ombres du bord de piste : 0 coupées ; 1 (proches seulement) vaut 2 ici, un composant n'ayant pas d'ombre par distance. Auto : toutes.
		const bool bShadows = Setting(RG_HOST_RENDER_SETTING_TRACKSIDE_SHADOWS) != 0;
		for (TActorIterator<ARacingTrackside> It(World); It; ++It)
		{
			TArray<UHierarchicalInstancedStaticMeshComponent*> Components;
			It->GetComponents<UHierarchicalInstancedStaticMeshComponent>(Components);
			for (UHierarchicalInstancedStaticMeshComponent* Component : Components)
			{
				if (Component->GetName().StartsWith(TEXT("Trackside_wf_"))) Component->SetCullDistances(0, TracksideSmallCullCm());
				else
				{
					if (Component->CastShadow != bShadows) Component->SetCastShadow(bShadows);
					Component->SetCullDistances(0, TracksideFarCullCm());
				}
			}
		}
	}
}

void ARacingTrackside::BeginPlay()
{
	Super::BeginPlay();
	// Composants posés à l'import, avant que le réglage soit connu : on relit la distance.
	RacingRender::ApplyTracksideDistance(GetWorld());
}

bool ARacingTrackside::EffectOn()
{
	return CVarTrackside.GetValueOnGameThread() != 0;
}

int32 ARacingTrackside::AddAsset(FName ComponentName, UStaticMesh* Mesh, const TArray<FTransform>& Transforms, const TArray<FString>& Keys)
{
	if (!Mesh) return 0;
	// Petits objets du pied de mur (wf_*, plan 94) : absents quand le réglage « Pied de mur » est Coupé (0) ; au-delà de la distance du réglage « Distance des objets de bord de piste » (Auto : 60 m, fin du LOD1) ils ne s'affichent plus, sans ombre portée.
	const bool bSmall = ComponentName.ToString().StartsWith(TEXT("Trackside_wf_"));
	if (bSmall && RacingRender::Setting(RG_HOST_RENDER_SETTING_WALL_FOOT) == 0) return 0;
	UHierarchicalInstancedStaticMeshComponent* Objects = NewObject<UHierarchicalInstancedStaticMeshComponent>(this, ComponentName, RF_Transactional);
	Objects->SetMobility(EComponentMobility::Static);
	Objects->SetStaticMesh(Mesh);
	Objects->SetCollisionEnabled(ECollisionEnabled::NoCollision);
	if (bSmall)
	{
		Objects->SetCastShadow(false);
		Objects->SetCullDistances(0, RacingRender::TracksideSmallCullCm());
	}
	Objects->SetupAttachment(GetRootComponent());
	AddInstanceComponent(Objects);
	Objects->RegisterComponent();
	const int32 First = Objects->GetInstanceCount();
	Objects->AddInstances(Transforms, false, true);
	for (int32 i = 0; i < Keys.Num() && i < Transforms.Num(); ++i)
	{
		if (Keys[i].IsEmpty()) continue;
		SourceKeys.Add(Keys[i]);
		SourceComponents.Add(Objects);
		SourceInstances.Add(First + i);
	}
	return Objects->GetInstanceCount();
}

bool ARacingTrackside::DetachSource(const FString& Key, UStaticMesh*& OutMesh, FTransform& OutWorld)
{
	const int32 Row = SourceKeys.IndexOfByKey(Key);
	if (Row == INDEX_NONE) return false;
	UHierarchicalInstancedStaticMeshComponent* Objects = SourceComponents[Row];
	const int32 Instance = SourceInstances[Row];
	if (!Objects || !Objects->GetInstanceTransform(Instance, OutWorld, true) || OutWorld.GetScale3D().IsNearlyZero()) return false;
	OutMesh = Objects->GetStaticMesh();
	// Masquée sans retrait : les rangs des autres instances restent valables.
	FTransform Hidden = OutWorld;
	Hidden.SetScale3D(FVector::ZeroVector);
	Objects->UpdateInstanceTransform(Instance, Hidden, true, true, true);
	return OutMesh != nullptr;
}

void ARacingTrackside::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	const bool bOn = EffectOn();
	if (bOn == bShown) return;
	bShown = bOn;
	SetActorHiddenInGame(!bOn);
}
