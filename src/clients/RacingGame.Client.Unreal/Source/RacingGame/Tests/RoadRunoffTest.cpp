#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingRoadComposite.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingRoadRunoffTest, "RacingGame.Road.Runoff",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

bool FRacingRoadRunoffTest::RunTest(const FString& Parameters)
{
	constexpr float Tolerance = 1e-3f;
	const FRacingRoadRunoff Slope = RacingRoad::RunoffDirection(FVector3f(0.0499f, 0.f, 0.99875f));
	TestTrue(TEXT("pente : ruissellement"), Slope.bActive);
	TestEqual(TEXT("pente"), Slope.Slope, 0.0499f, Tolerance);
	TestEqual(TEXT("direction x"), Slope.Direction.X, 1.f, Tolerance);
	TestEqual(TEXT("direction y"), Slope.Direction.Y, 0.f, Tolerance);
	TestEqual(TEXT("vitesse"), Slope.Speed, 0.3995f, Tolerance);
	TestFalse(TEXT("plat : aucun ruissellement"), RacingRoad::RunoffDirection(FVector3f(0.f, 0.f, 1.f)).bActive);
	return true;
}

#endif
