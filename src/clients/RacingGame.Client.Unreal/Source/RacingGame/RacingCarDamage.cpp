#include "RacingGameStrict.h"
#include "RacingCarDamage.h"
#include "RacingHostApi.h"
#include "RacingHostSettings.h"
#include "Components/SkeletalMeshComponent.h"
#include "Engine/SkeletalMesh.h"

void URacingCarDamage::Bind(const TArray<TObjectPtr<USceneComponent>>& Candidates, const TArray<FString>& ZoneNames,
	TFunctionRef<USceneComponent*(const FString&)> FindNode)
{
	Morphs.Reset();
	for (const TObjectPtr<USceneComponent>& Component : Candidates)
	{
		USkeletalMeshComponent* Skeletal = Cast<USkeletalMeshComponent>(Component.Get());
		if (!Skeletal || !Skeletal->GetSkeletalMeshAsset()) continue;
		for (int32 Zone = 0; Zone < ZoneNames.Num(); ++Zone)
		{
			const FName Target(*(TEXT("dmg_") + ZoneNames[Zone]));
			if (Skeletal->GetSkeletalMeshAsset()->FindMorphTarget(Target))
			{
				FRacingDamageMorph Morph;
				Morph.Mesh = Skeletal;
				Morph.Target = Target;
				Morph.Zone = Zone;
				Morphs.Add(Morph);
			}
		}
	}
	Splitter = FindNode(TEXT("dmg_splitter"));
	Wing = FindNode(TEXT("dmg_wing"));
	UE_LOG(LogRacingHost, Log, TEXT("RG_DAMAGE cibles=%d zones=%d splitter=%d wing=%d"), Morphs.Num(), ZoneNames.Num(),
		Splitter ? 1 : 0, Wing ? 1 : 0);
}

void URacingCarDamage::Present(const rg_damage_view& Damage)
{
	Present(Damage.zone_weight01.items, Damage.splitter_detached != 0, Damage.wing_detached != 0);
}

void URacingCarDamage::Present(const float* ZoneWeights, bool bSplitterDetachedPublished, bool bWingDetachedPublished)
{
	for (const FRacingDamageMorph& Morph : Morphs)
	{
		float Weight = FMath::IsFinite(ForcedWeight) ? ForcedWeight
			: (Morph.Zone >= 0 && Morph.Zone < 10 && FMath::IsFinite(ZoneWeights[Morph.Zone]) ? ZoneWeights[Morph.Zone] : 0.f);
		Weight = FMath::Clamp(Weight, 0.f, 1.f);
		if (Morph.Mesh) Morph.Mesh->SetMorphTarget(Morph.Target, Weight);
	}
	const bool bForcedDetach = FMath::IsFinite(ForcedDetach);
	const bool bSplitterDetached = bForcedDetach ? ForcedDetach >= 0.5f : bSplitterDetachedPublished;
	const bool bWingDetached = bForcedDetach ? ForcedDetach >= 0.5f : bWingDetachedPublished;
	if (Splitter) Splitter->SetVisibility(!bSplitterDetached, true);
	if (Wing) Wing->SetVisibility(!bWingDetached, true);
}

void URacingCarDamage::SetOverrides(float Weight, float Detach)
{
	ForcedWeight = Weight;
	ForcedDetach = Detach;
}
