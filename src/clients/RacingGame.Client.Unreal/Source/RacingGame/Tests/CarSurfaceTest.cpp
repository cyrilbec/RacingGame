#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingCarSurface.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingCarSurfaceTest, "RacingGame.Car.Surface",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

// Les règles (intégration, rayures, lueur des disques) sont testées par l'hôte ; ici : application de view.surface.
bool FRacingCarSurfaceTest::RunTest(const FString& Parameters)
{
	constexpr float Tol = 1e-6f;
	rg_vehicle_surface_view V = {};
	V.spray = 0.1f; V.front = 0.5f; V.top = 0.05f; V.wet = 0.7f; V.dust = 0.2f; V.scratch = 0.3f; V.bugs = 0.4f; V.rubber = 0.6f;
	V.disc_glow.items[1] = { 1.f, 0.5f, 0.25f, 3.f };
	FRacingCarSurfaceState State;
	State.Apply(V);
	TestNearlyEqual(TEXT("projections"), State.Spray, 0.1f, Tol);
	TestNearlyEqual(TEXT("mouille"), State.Wet, 0.7f, Tol);
	TestNearlyEqual(TEXT("poussiere de frein"), State.Dust, 0.2f, Tol);
	TestNearlyEqual(TEXT("rayures"), State.Scratch, 0.3f, Tol);
	TestNearlyEqual(TEXT("insectes"), State.Bugs, 0.4f, Tol);
	TestNearlyEqual(TEXT("gomme"), State.Rubber, 0.6f, Tol);
	TestNearlyEqual(TEXT("salete : avant pondere 0,7"), State.DirtLevel(), 0.35f, Tol);
	TestNearlyEqual(TEXT("disque AvD energie"), State.Glow[1].Energy, 3.f, Tol);
	TestNearlyEqual(TEXT("disque AvD vert"), State.Glow[1].Color.G, 0.5f, Tol);
	TestNearlyEqual(TEXT("disque AvG eteint"), State.Glow[0].Energy, 0.f, Tol);
	State.Reset();
	TestNearlyEqual(TEXT("reinitialisation"), State.Wet, 0.f, Tol);
	return true;
}

#endif
