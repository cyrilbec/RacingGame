#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingParticlePool.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingParticlesBallisticTest, "RacingGame.Particles.Ballistic",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

bool FRacingParticlesBallisticTest::RunTest(const FString& Parameters)
{
	const FVector3f Origin(0.f, 0.f, 0.f), Velocity(1000.f, 0.f, 500.f);
	const FVector3f Free = RacingParticles::Position(Origin, Velocity, 0.f, 0.5f);
	TestEqual(TEXT("k=0 x"), Free.X, 500.f, 0.01f);
	TestEqual(TEXT("k=0 y"), Free.Y, 0.f, 0.01f);
	TestEqual(TEXT("k=0 z"), Free.Z, 127.5f, 0.01f);
	const FVector3f Damped = RacingParticles::Position(Origin, Velocity, 2.f, 0.5f);
	TestEqual(TEXT("k=2 x"), Damped.X, 316.06f, 0.01f);
	TestEqual(TEXT("k=2 y"), Damped.Y, 0.f, 0.01f);
	TestEqual(TEXT("k=2 z"), Damped.Z, 67.90f, 0.05f);
	return true;
}

#endif
