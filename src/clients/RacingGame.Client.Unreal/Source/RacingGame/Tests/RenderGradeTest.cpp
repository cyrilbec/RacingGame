#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingLookGrade.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingRenderGradeTest, "RacingGame.Render.Grade",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

/** ColorLut (contrat-unreal.md) : 1 et 2 posent la table de l'étalonnage, 0 retire la surcharge ; Auto (négatif) = Diffusion. */
bool FRacingRenderGradeTest::RunTest(const FString& Parameters)
{
	FPostProcessSettings S;
	RacingLook::ApplyGrade(S, 1);
	TestTrue(TEXT("Diffusion : surcharge active"), S.bOverride_ColorGradingLUT);
	TestNotNull(TEXT("Diffusion : table non nulle"), S.ColorGradingLUT.Get());
	TestEqual(TEXT("Diffusion : intensité 1"), S.ColorGradingIntensity, 1.f);
	UObject* Diffusion = S.ColorGradingLUT.Get();

	RacingLook::ApplyGrade(S, 2);
	TestNotNull(TEXT("Film : table non nulle"), S.ColorGradingLUT.Get());
	TestTrue(TEXT("Film : autre table que Diffusion"), S.ColorGradingLUT.Get() != Diffusion);

	RacingLook::ApplyGrade(S, 0);
	TestFalse(TEXT("Neutre : surcharge retirée"), S.bOverride_ColorGradingLUT);

	RacingLook::ApplyGrade(S, -1);
	TestTrue(TEXT("Auto : Diffusion"), S.bOverride_ColorGradingLUT && S.ColorGradingLUT.Get() == Diffusion);
	return true;
}

#endif
