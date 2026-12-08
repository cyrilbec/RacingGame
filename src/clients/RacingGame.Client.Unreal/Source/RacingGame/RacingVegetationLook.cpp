#include "RacingGameStrict.h"
#include "RacingVegetationLook.h"
#include "RacingRender.h"
#include "RacingRenderQuality.h"
#include "Engine/World.h"
#include "Materials/MaterialParameterCollection.h"
#include "Materials/MaterialParameterCollectionInstance.h"
#include "rg_host.h"

namespace RacingRender
{
	namespace
	{
		UMaterialParameterCollectionInstance* Instance(UWorld* World)
		{
			if (!World) return nullptr;
			UMaterialParameterCollection* Collection = LoadObject<UMaterialParameterCollection>(nullptr, TEXT("/Game/Generated/Materials/MPC_RgVegetation.MPC_RgVegetation"));
			if (!Collection)
			{
				UE_LOG(LogRacingRender, Error, TEXT("RG_ENV materiau absent : MPC_RgVegetation (tools/unreal/build-materials.ps1)"));
				return nullptr;
			}
			return World->GetParameterCollectionInstance(Collection);
		}
	}

	void ApplyVegetationLook(int32 Setting, int32 Value, UWorld* World)
	{
		if (Setting != RG_HOST_RENDER_SETTING_UNREAL_LEAF_TRANSMISSION) return;
		UMaterialParameterCollectionInstance* Collection = Instance(World);
		if (!Collection) return;
		const float Active = Value >= 0 ? (Value > 0 ? 1.f : 0.f) : (CurrentQuality() >= 1 ? 1.f : 0.f);
		Collection->SetScalarParameterValue(TEXT("LeafTransmission"), Active);
	}

	float LeafTransmissionValue(UWorld* World)
	{
		float Out = -1.f;
		if (UMaterialParameterCollectionInstance* Collection = Instance(World))
			if (!Collection->GetScalarParameterValue(TEXT("LeafTransmission"), Out)) Out = -1.f;
		return Out;
	}
}
