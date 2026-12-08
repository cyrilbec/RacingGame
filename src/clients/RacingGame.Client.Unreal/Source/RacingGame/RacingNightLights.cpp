#include "RacingGameStrict.h"
#include "RacingNightLights.h"
#include "RacingHostSettings.h"
#include "RacingVehicleScene.h"
#include "RacingRenderSettings.h"
#include "Components/InstancedStaticMeshComponent.h"
#include "Components/LocalLightComponent.h"
#include "Components/MeshComponent.h"
#include "Components/PointLightComponent.h"
#include "Components/SpotLightComponent.h"
#include "Engine/StaticMesh.h"
#include "Engine/World.h"
#include "EngineUtils.h"
#include "GameFramework/Actor.h"
#include "Materials/MaterialInstanceDynamic.h"

namespace
{
	FLinearColor Kelvin(float K) { return FLinearColor::MakeFromColorTemperature(FMath::Clamp(K, 1000.f, 15000.f)); }

	/** Premier nom présent parmi les candidats (la casse et les espaces varient d'un maître glTF à l'autre). */
	FName FirstPresent(const TSet<FName>& Names, std::initializer_list<const TCHAR*> Candidates)
	{
		for (const TCHAR* Candidate : Candidates)
			if (Names.Contains(FName(Candidate))) return FName(Candidate);
		return NAME_None;
	}
}

void FRacingNightLights::Create(AActor* Owner, UWorld* World, const FString& StageId, const RacingStageScene::FNightLights& Night)
{
	Lights.Reset();
	Fixtures.Reset();
	Emissive.Reset();
	FixtureCount = 0;
	if (!Owner || !World || StageId.IsEmpty()) return;
	for (const RacingStageScene::FNightLight& Item : Night.Lights)
	{
		if (Lights.Num() >= MaxLights) break;
		const float Outer = FMath::Clamp(Item.OuterConeDeg, 1.f, 80.f);
		const float Range = FMath::Max(Item.RangeCm, 100.f);
		ULocalLightComponent* Light = nullptr;
		if (Item.bPoint)
		{
			UPointLightComponent* Point = NewObject<UPointLightComponent>(Owner, *FString::Printf(TEXT("NightLight_%d"), Lights.Num()));
			Point->SetAttenuationRadius(Range);
			Light = Point;
		}
		else
		{
			USpotLightComponent* Spot = NewObject<USpotLightComponent>(Owner, *FString::Printf(TEXT("NightLight_%d"), Lights.Num()));
			Spot->SetAttenuationRadius(Range);
			Spot->SetOuterConeAngle(Outer);
			Spot->SetInnerConeAngle(Outer * 0.6f);
			Light = Spot;
		}
		Light->SetMobility(EComponentMobility::Movable);
		Light->SetIntensityUnits(ELightUnits::Candelas);
		Light->SetIntensity(Item.Candela);
		Light->SetLightColor(Kelvin(Item.ColorK), false);
		Light->SetCastShadows(Item.bCastsShadows);
		Light->SetVolumetricScatteringIntensity(0.f);
		Light->MaxDrawDistance = CutoffCm;
		Light->MaxDistanceFadeRange = CutoffFadeCm;
		Light->SetVisibility(false);
		Light->SetupAttachment(Owner->GetRootComponent());
		Light->RegisterComponent();
		Light->SetWorldLocationAndRotation(Item.PositionCm, FRotationMatrix::MakeFromX(Item.Direction.GetSafeNormal()).Rotator());
		Lights.Add(Light);
	}
	BuildFixtures(Owner, Night.Fixtures);
	BuildEmissive(World, Night.Emissive);
	UE_LOG(LogRacingHost, Log, TEXT("RG_NIGHT circuit %s : sources=%d appareils=%d surfaces emissives=%d"), *StageId, Lights.Num(), FixtureCount, Emissive.Num());
}

void FRacingNightLights::BuildFixtures(AActor* Owner, const TArray<RacingStageScene::FNightFixture>& Items)
{
	UStaticMesh* Plane = LoadObject<UStaticMesh>(nullptr, TEXT("/Engine/BasicShapes/Plane.Plane"));
	UMaterialInterface* Base = LoadObject<UMaterialInterface>(nullptr, TEXT("/Game/Generated/Materials/Car/M_RgCarTrim.M_RgCarTrim"));
	if (!Plane || !Base)
	{
		UE_LOG(LogRacingHost, Warning, TEXT("RG_NIGHT appareils : plan ou materiau M_RgCarTrim absent (tools/unreal/build-materials.ps1)"));
		return;
	}
	// Un composant instancié par couple (luminance, couleur) : un matériau chacun. Les appareils regardent le sol (le plan d'Unreal regarde vers le haut).
	TMap<FString, int32> Groups;
	TArray<UInstancedStaticMeshComponent*> Meshes;
	for (const RacingStageScene::FNightFixture& Item : Items)
	{
		const float Nits = Item.Nits, K = Item.ColorK;
		const FString Key = FString::Printf(TEXT("%.0f_%.0f"), Nits, K);
		int32* Index = Groups.Find(Key);
		if (!Index)
		{
			UInstancedStaticMeshComponent* Mesh = NewObject<UInstancedStaticMeshComponent>(Owner, *FString::Printf(TEXT("NightFixtures_%d"), Meshes.Num()));
			Mesh->SetStaticMesh(Plane);
			Mesh->SetMobility(EComponentMobility::Movable);
			Mesh->SetCollisionEnabled(ECollisionEnabled::NoCollision);
			Mesh->SetCastShadow(false);
			Mesh->bAffectDistanceFieldLighting = false;
			Mesh->bAffectDynamicIndirectLighting = false;
			Mesh->SetCullDistance(CutoffCm * 2.f);
			Mesh->SetVisibility(false);
			Mesh->SetupAttachment(Owner->GetRootComponent());
			Mesh->RegisterComponent();
			FFixtureGroup Group;
			Group.Mesh = Mesh;
			Group.Material = UMaterialInstanceDynamic::Create(Base, Mesh);
			Group.Material->SetVectorParameterValue(TEXT("BaseColor"), FLinearColor(0.02f, 0.02f, 0.02f));
			Group.Material->SetVectorParameterValue(TEXT("EmissiveFactor"), Kelvin(K));
			Group.Material->SetScalarParameterValue(TEXT("EmissiveStrength"), 0.f);
			Group.Nits = Nits;
			Group.Color = Kelvin(K);
			Mesh->SetMaterial(0, Group.Material);
			Meshes.Add(Mesh);
			Index = &Groups.Add(Key, Fixtures.Add(Group));
		}
		const FTransform Transform(FRotator(180.0, 0.0, 0.0), Item.PositionCm, FVector(Item.SizeXCm / 100.0, Item.SizeYCm / 100.0, 1.0));
		Meshes[*Index]->AddInstance(Transform, true);
		++FixtureCount;
	}
}

void FRacingNightLights::BuildEmissive(UWorld* World, const TArray<RacingStageScene::FNightEmissive>& Items)
{
	// Noms d'asset des matériaux de la scène visés (résolus par l'hôte), avec leurs paramètres d'émission ; un matériau, une instance dynamique pour tous ses emplois.
	TMap<FString, const RacingStageScene::FNightEmissive*> Targets;
	for (const RacingStageScene::FNightEmissive& Item : Items)
		for (const FString& Name : Item.Assets) Targets.Add(Name, &Item);
	if (Targets.IsEmpty() || !World) return;
	TMap<FString, int32> Made;
	TSet<FString> Unsupported;
	for (TActorIterator<AActor> It(World); It; ++It)
	{
		TInlineComponentArray<UMeshComponent*> Meshes;
		It->GetComponents(Meshes);
		for (UMeshComponent* Mesh : Meshes)
			for (int32 Slot = 0; Slot < Mesh->GetNumMaterials(); ++Slot)
			{
				UMaterialInterface* Source = Mesh->GetMaterial(Slot);
				if (!Source) continue;
				const RacingStageScene::FNightEmissive* const* Entry = Targets.Find(Source->GetName());
				if (!Entry) continue;
				int32* Index = Made.Find(Source->GetName());
				if (!Index)
				{
					TArray<FMaterialParameterInfo> Info;
					TArray<FGuid> Ids;
					TSet<FName> Vectors, Scalars;
					Source->GetAllVectorParameterInfo(Info, Ids);
					for (const FMaterialParameterInfo& P : Info) Vectors.Add(P.Name);
					Info.Reset();
					Source->GetAllScalarParameterInfo(Info, Ids);
					for (const FMaterialParameterInfo& P : Info) Scalars.Add(P.Name);
					FEmissiveSurface Surface;
					Surface.Factor = FirstPresent(Vectors, { TEXT("EmissiveFactor"), TEXT("emissive factor"), TEXT("Emissive Factor"), TEXT("emissiveFactor") });
					Surface.Strength = FirstPresent(Scalars, { TEXT("EmissiveStrength"), TEXT("emissive strength"), TEXT("Emissive Strength"), TEXT("emissiveStrength") });
					if (Surface.Factor.IsNone())
					{
						if (!Unsupported.Contains(Source->GetName()))
						{
							Unsupported.Add(Source->GetName());
							UE_LOG(LogRacingHost, Warning, TEXT("RG_NIGHT materiau %s : aucun parametre d'emission (EmissiveFactor), laisse tel quel"), *Source->GetName());
						}
						continue;
					}
					Surface.Material = UMaterialInstanceDynamic::Create(Source, World);
					Surface.RestFactor = Surface.Material->K2_GetVectorParameterValue(Surface.Factor);
					Surface.RestStrength = Surface.Strength.IsNone() ? 1.f : Surface.Material->K2_GetScalarParameterValue(Surface.Strength);
					Surface.Nits = (*Entry)->Nits * FMath::Clamp((*Entry)->LitFraction, 0.f, 1.f);
					Surface.Color = Kelvin((*Entry)->ColorK);
					Index = &Made.Add(Source->GetName(), Emissive.Add(Surface));
				}
				Mesh->SetMaterial(Slot, Emissive[*Index].Material);
			}
	}
}

void FRacingNightLights::Present(bool bActive, bool bTrackLightsOn, float EmissiveScale)
{
	if (Lights.IsEmpty() && Fixtures.IsEmpty() && Emissive.IsEmpty()) return;
	const int32 Setting = RacingRender::Setting(RG_HOST_RENDER_SETTING_TRACK_LIGHTS);
	const bool bWanted = bActive && bTrackLightsOn && Setting != 0;
	const float Scale = bWanted ? EmissiveScale : 0.f;
	if (bWanted != bOn)
	{
		bOn = bWanted;
		for (ULightComponent* Light : Lights) Light->SetVisibility(bWanted);
		for (const FFixtureGroup& Group : Fixtures)
			if (Group.Mesh) Group.Mesh->SetVisibility(bWanted);
		LastScale = -1.f;
	}
	if (FMath::Abs(Scale - LastScale) <= 1e-9f + 1e-3f * Scale) return;
	LastScale = Scale;
	Write(Scale);
}

void FRacingNightLights::Write(float Scale)
{
	const bool bRest = !bOn;
	for (const FFixtureGroup& Group : Fixtures) Group.Material->SetScalarParameterValue(TEXT("EmissiveStrength"), Group.Nits * Scale);
	for (const FEmissiveSurface& Surface : Emissive)
	{
		if (bRest)
		{
			Surface.Material->SetVectorParameterValue(Surface.Factor, Surface.RestFactor);
			if (!Surface.Strength.IsNone()) Surface.Material->SetScalarParameterValue(Surface.Strength, Surface.RestStrength);
		}
		else if (Surface.Strength.IsNone()) Surface.Material->SetVectorParameterValue(Surface.Factor, Surface.Color * (Surface.Nits * Scale));
		else
		{
			Surface.Material->SetVectorParameterValue(Surface.Factor, Surface.Color);
			Surface.Material->SetScalarParameterValue(Surface.Strength, Surface.Nits * Scale);
		}
	}
}
