#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingGroundFields.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingGroundFieldsTest, "RacingGame.Road.GroundFields",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

/** Champs de sol : conversion des octets de l'hôte et fenêtres neutres sans texture. */
bool FRacingGroundFieldsTest::RunTest(const FString& Parameters)
{
	const uint8 Rgba[8] = { 10, 20, 30, 40, 128, 129, 130, 131 };
	uint8 Bgra[8] = {};
	FRacingGroundFields::RgbaToBgra(Rgba, 2, Bgra);
	TestEqual(TEXT("bleu"), static_cast<int32>(Bgra[0]), 30);
	TestEqual(TEXT("vert"), static_cast<int32>(Bgra[1]), 20);
	TestEqual(TEXT("rouge"), static_cast<int32>(Bgra[2]), 10);
	TestEqual(TEXT("alpha"), static_cast<int32>(Bgra[3]), 40);
	TestEqual(TEXT("second pixel : rouge"), static_cast<int32>(Bgra[6]), 128);

	// Sans texture : taille de fenêtre nulle (matériaux inchangés), texel conservé.
	const FRacingGroundFields Empty;
	TestEqual(TEXT("herbe : taille nulle"), Empty.GrassWindow().B, 0.f);
	TestNearlyEqual(TEXT("herbe : texel de 8 cm"), Empty.GrassWindow().A, 0.08f, 1e-6f);
	TestEqual(TEXT("ornieres : taille nulle"), Empty.RutWindow().B, 0.f);
	TestNearlyEqual(TEXT("ornieres : texel de 4 cm"), Empty.RutWindow().A, 0.04f, 1e-6f);
	return true;
}

#endif
