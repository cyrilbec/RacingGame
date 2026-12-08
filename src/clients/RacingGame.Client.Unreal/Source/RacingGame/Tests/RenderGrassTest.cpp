#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "Engine/World.h"
#include "../RacingRender.h"
#include "../RacingVegetationLook.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingRenderGrassTest, "RacingGame.Render.Grass",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

/** GrassVariation de MPC_RgWind : la valeur écrite pour 0 et 1 est relue (plan 86). */
bool FRacingRenderGrassTest::RunTest(const FString& Parameters)
{
	using namespace RacingRender;
	UWorld* World = UWorld::CreateWorld(EWorldType::Game, false);
	if (!TestNotNull(TEXT("monde"), World)) return false;
	ApplyGrassVariation(0, World);
	TestEqual(TEXT("GrassVariation uniforme"), GrassVariationValue(World), 0.f);
	ApplyGrassVariation(1, World);
	TestEqual(TEXT("GrassVariation variée"), GrassVariationValue(World), 1.f);
	World->DestroyWorld(false);
	return true;
}

#endif
