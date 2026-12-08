#include "RacingGameStrict.h"
#include "RacingCarLamps.h"
#include "Components/MeshComponent.h"
#include "Components/SpotLightComponent.h"
#include "GameFramework/Actor.h"
#include "Materials/MaterialInstanceDynamic.h"

namespace
{
	const FName FactorName(TEXT("EmissiveFactor")), StrengthName(TEXT("EmissiveStrength"));
	constexpr uint8 FlagHeadlights = 1, FlagTail = 2, FlagBrake = 4, FlagRain = 8, FlagReal = 16;

	bool SameNits(float A, float B) { return FMath::Abs(A - B) <= 1e-6f + 1e-3f * FMath::Max(FMath::Abs(A), FMath::Abs(B)); }
}

bool FRacingCarLamps::Create(AActor* Owner, USceneComponent* Model, const RacingVehicleScene::FLamps& InLamps, double Factor, const FVector& Origin)
{
	Lamps = InLamps;
	Spots.Reset();
	Lenses.Reset();
	if (!Owner || !Model || !Lamps.bValid || !(Factor > 0.0)) return false;
	HeadColor = FLinearColor::MakeFromColorTemperature(FMath::Clamp(Lamps.ColorK, 1000.f, 15000.f));
	for (const FVector& Iso : Lamps.HeadAnchorsIso)
	{
		if (Spots.Num() >= MaxSpots) break;
		USpotLightComponent* Spot = NewObject<USpotLightComponent>(Owner, *FString::Printf(TEXT("NightHeadlight_%d"), Spots.Num()));
		Spot->SetMobility(EComponentMobility::Movable);
		Spot->SetupAttachment(Model);
		// Ancre ISO (x avant, y gauche, z haut, mètres) vers le repère du modèle importé : (x, -y, z) * 100 / Factor + origine (comme ToModel du pawn).
		Spot->SetRelativeLocation(FVector(Iso.X, -Iso.Y, Iso.Z) * (100.0 / Factor) + Origin);
		Spot->SetRelativeRotation(FRotator(-Lamps.PitchDownDeg, 0.0, 0.0));
		Spot->SetIntensityUnits(ELightUnits::Candelas);
		Spot->SetIntensity(Lamps.Candela);
		Spot->SetLightColor(HeadColor, false);
		Spot->SetAttenuationRadius(SpotRangeCm);
		Spot->SetOuterConeAngle(FMath::Clamp(Lamps.OuterConeDeg, 1.f, 80.f));
		Spot->SetInnerConeAngle(FMath::Clamp(Lamps.InnerConeDeg, 0.f, Lamps.OuterConeDeg));
		Spot->SetCastShadows(false);
		Spot->SetVolumetricScatteringIntensity(0.f);
		Spot->SetVisibility(false);
		Spot->RegisterComponent();
		Spots.Add(Spot);
	}
	CollectLenses(Model);
	return Spots.Num() > 0 || Lenses.Num() > 0;
}

void FRacingCarLamps::CollectLenses(USceneComponent* Model)
{
	TMap<FString, int32> Roles;
	for (const FString& Name : Lamps.HeadLens) Roles.FindOrAdd(Name) |= 1;
	for (const FString& Name : Lamps.TailLens) Roles.FindOrAdd(Name) |= 2;
	for (const FString& Name : Lamps.RainLens) Roles.FindOrAdd(Name) |= 4;
	if (Roles.IsEmpty()) return;
	TMap<FString, int32> Made;
	TArray<USceneComponent*> All;
	Model->GetChildrenComponents(true, All);
	for (USceneComponent* Node : All)
	{
		UMeshComponent* Mesh = Cast<UMeshComponent>(Node);
		if (!Mesh) continue;
		for (int32 Slot = 0; Slot < Mesh->GetNumMaterials(); ++Slot)
		{
			UMaterialInterface* Source = Mesh->GetMaterial(Slot);
			if (!Source) continue;
			const int32* Role = Roles.Find(Source->GetName());
			if (!Role) continue;
			int32* Index = Made.Find(Source->GetName());
			if (!Index)
			{
				UMaterialInstanceDynamic* Material = UMaterialInstanceDynamic::Create(Source, Mesh);
				if (!Material) continue;
				FLens Lens;
				Lens.Material = Material;
				Lens.Roles = *Role;
				Lens.RestFactor = Material->K2_GetVectorParameterValue(FactorName);
				Lens.RestStrength = Material->K2_GetScalarParameterValue(StrengthName);
				Index = &Made.Add(Source->GetName(), Lenses.Add(Lens));
			}
			Mesh->SetMaterial(Slot, Lenses[*Index].Material);
		}
	}
}

void FRacingCarLamps::Present(bool bActive, uint8 Flags, float EmissiveScale, bool bShadow)
{
	const bool bHeadlights = bActive && (Flags & FlagHeadlights) != 0;
	const bool bReal = bHeadlights && (Flags & FlagReal) != 0;
	if (bReal != bRealOn)
	{
		bRealOn = bReal;
		for (USpotLightComponent* Spot : Spots) Spot->SetVisibility(bReal);
	}
	if (Spots.Num() > 0 && bShadow != bShadowApplied)
	{
		bShadowApplied = bShadow;
		Spots[0]->SetCastShadows(bShadow);
	}
	const float Head = bHeadlights ? HeadlightLensNits * EmissiveScale : 0.f;
	const bool bTail = bActive && (Flags & FlagTail) != 0;
	const bool bBrake = bActive && (Flags & FlagBrake) != 0;
	const float TailNits = bBrake ? Lamps.BrakeNits : (bTail ? Lamps.TailNits : 0.f);
	const float Tail = bActive ? TailNits * EmissiveScale : 0.f;
	const float Rain = bActive && (Flags & FlagRain) != 0 ? Lamps.RainNits * EmissiveScale : 0.f;
	static const FLinearColor RainColor(1.f, 0.1f, 0.03f);
	for (FLens& Lens : Lenses)
	{
		if (!bActive)
		{
			// Mode 0 : valeur de l'import, rien d'autre n'est posé.
			if (!Lens.bRest)
			{
				Lens.bRest = true;
				Lens.LastNits = -1.f;
				Lens.Material->SetVectorParameterValue(FactorName, Lens.RestFactor);
				Lens.Material->SetScalarParameterValue(StrengthName, Lens.RestStrength);
			}
			continue;
		}
		float Nits = 0.f;
		FLinearColor Color = Lamps.TailColor;
		if ((Lens.Roles & 1) != 0 && Head > Nits) { Nits = Head; Color = HeadColor; }
		if ((Lens.Roles & 2) != 0 && Tail > Nits) { Nits = Tail; Color = Lamps.TailColor; }
		if ((Lens.Roles & 4) != 0 && Rain > Nits) { Nits = Rain; Color = RainColor; }
		if (!Lens.bRest && SameNits(Nits, Lens.LastNits) && Color == Lens.LastColor) continue;
		Lens.bRest = false;
		Lens.LastNits = Nits;
		Lens.LastColor = Color;
		Lens.Material->SetVectorParameterValue(FactorName, Color);
		Lens.Material->SetScalarParameterValue(StrengthName, Nits);
	}
}
