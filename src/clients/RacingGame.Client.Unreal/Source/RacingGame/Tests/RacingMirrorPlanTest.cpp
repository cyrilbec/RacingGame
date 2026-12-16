#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingMirrors.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingMirrorPlanTest, "RacingGame.Render.MirrorPlan",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

/** Tables de contrat-conception.md, section E : valeur par valeur. */
bool FRacingMirrorPlanTest::RunTest(const FString& Parameters)
{
	using namespace RacingMirrorPlan;
	TestTrue(TEXT("non affiché, hors cadence"), ShouldCapture(false, false, false, false));
	TestTrue(TEXT("non affiché, rotation servie"), ShouldCapture(false, true, true, true));
	TestFalse(TEXT("affiché, pas dû"), ShouldCapture(true, false, true, false));
	TestTrue(TEXT("dû, sans rotation, rien servi"), ShouldCapture(true, true, false, false));
	TestTrue(TEXT("dû, sans rotation, déjà servi"), ShouldCapture(true, true, false, true));
	TestTrue(TEXT("dû, rotation, rien servi"), ShouldCapture(true, true, true, false));
	TestFalse(TEXT("dû, rotation, déjà servi"), ShouldCapture(true, true, true, true));
	TestTrue(TEXT("999 cm pour 10 m"), IsSmallDecor(999.0, 10.0));
	TestTrue(TEXT("1000 cm pour 10 m"), IsSmallDecor(1000.0, 10.0));
	TestFalse(TEXT("1000,1 cm pour 10 m"), IsSmallDecor(1000.1, 10.0));
	TestTrue(TEXT("0 cm pour 10 m"), IsSmallDecor(0.0, 10.0));
	return true;
}

#endif
