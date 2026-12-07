#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingCloudField.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingCloudCoverageTest, "RacingGame.Clouds.Coverage",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

bool FRacingCloudCoverageTest::RunTest(const FString& Parameters)
{
	TArray<uint8> A, B;
	FRacingCloudField::Generate(A);
	FRacingCloudField::Generate(B);
	if (!TestEqual(TEXT("taille"), A.Num(), FRacingCloudField::Size * FRacingCloudField::Size)) return false;
	TestTrue(TEXT("deux appels identiques"), A == B);
	for (const float C : { 0.2f, 0.5f, 0.8f })
	{
		int64 Above = 0;
		for (const uint8 V : A) if (V / 255.f > 1.f - C) ++Above;
		const double Share = (double)Above / A.Num();
		TestTrue(*FString::Printf(TEXT("part %.3f pour c=%.1f"), Share, C), FMath::Abs(Share - C) <= 0.005);
	}
	return true;
}

#endif
