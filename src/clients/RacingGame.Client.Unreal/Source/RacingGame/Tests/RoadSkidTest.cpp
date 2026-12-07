#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingSkidMarks.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingRoadSkidTest, "RacingGame.Road.Skid",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

bool FRacingRoadSkidTest::RunTest(const FString& Parameters)
{
	auto Point = [](float X, uint32 Ribbon)
	{
		return rg_skid_point{ { X, 0.f, 0.f }, { 0.f, 0.f, 1.f }, 30.f, 0.5f, Ribbon };
	};
	FRacingSkidQuad Quad;
	if (!TestTrue(TEXT("meme ruban"), RacingSkid::MakeQuad(Point(0.f, 4), Point(100.f, 4), Quad))) return false;
	const FVector Expected[4] = { { 0, -15, 1 }, { 0, 15, 1 }, { 100, -15, 1 }, { 100, 15, 1 } };
	for (int32 I = 0; I < 4; ++I) TestTrue(FString::Printf(TEXT("sommet %d"), I), Quad.P[I].Equals(Expected[I], 1e-3));
	TestEqual(TEXT("alpha A"), Quad.Alpha[0], 0.5f);
	TestEqual(TEXT("U gauche"), Quad.U[0], 0.f);
	TestEqual(TEXT("U droite"), Quad.U[1], 1.f);
	TestFalse(TEXT("rubans differents"), RacingSkid::MakeQuad(Point(0.f, 4), Point(100.f, 8), Quad));
	TestFalse(TEXT("points confondus"), RacingSkid::MakeQuad(Point(0.f, 4), Point(0.05f, 4), Quad));
	return true;
}

#endif
