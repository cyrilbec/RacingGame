#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "Engine/World.h"
#include "../RacingRender.h"
#include "../RacingVegetationLook.h"
#include "rg_host.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingRenderVegetationTest, "RacingGame.Render.Vegetation",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

/** LeafTransmission de MPC_RgVegetation : la valeur écrite pour 0 et 1 est relue (plan 86). */
bool FRacingRenderVegetationTest::RunTest(const FString& Parameters)
{
	using namespace RacingRender;
	UWorld* World = UWorld::CreateWorld(EWorldType::Game, false);
	if (!TestNotNull(TEXT("monde"), World)) return false;
	ApplyVegetationLook(RG_HOST_RENDER_SETTING_UNREAL_LEAF_TRANSMISSION, 0, World);
	TestEqual(TEXT("LeafTransmission coupée"), LeafTransmissionValue(World), 0.f);
	ApplyVegetationLook(RG_HOST_RENDER_SETTING_UNREAL_LEAF_TRANSMISSION, 1, World);
	TestEqual(TEXT("LeafTransmission active"), LeafTransmissionValue(World), 1.f);
	World->DestroyWorld(false);
	return true;
}

#endif
