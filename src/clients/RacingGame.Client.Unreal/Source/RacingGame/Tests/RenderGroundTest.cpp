#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingRender.h"
#include "../RacingRenderQuality.h"
#include "../RacingGroundLook.h"
#include "rg_host.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingRenderGroundTest, "RacingGame.Render.Ground",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

/** UnrealScannedSurfaces : le choix est relu, et le matériau source choisi pour une instance de test est l'original (0) ou son jumeau _Scan (1) (plan 86). */
bool FRacingRenderGroundTest::RunTest(const FString& Parameters)
{
	using namespace RacingRender;
	const FString Source = TEXT("/Game/Imported/Stages/test/Materials/asphalt_001.asphalt_001");
	ApplyGroundLook(RG_HOST_RENDER_SETTING_UNREAL_SCANNED_SURFACES, 0);
	TestFalse(TEXT("d'origine : scannés inactifs"), ScannedSurfacesActive());
	TestEqual(TEXT("d'origine : parent inchangé"), GroundSourcePath(Source), Source);
	ApplyGroundLook(RG_HOST_RENDER_SETTING_UNREAL_SCANNED_SURFACES, 1);
	TestTrue(TEXT("scannés : actifs"), ScannedSurfacesActive());
	TestEqual(TEXT("scannés : jumeau _Scan"), GroundSourcePath(Source), Source + TEXT("_Scan"));
	ApplyGroundLook(RG_HOST_RENDER_SETTING_UNREAL_SCANNED_SURFACES, RG_RENDER_AUTO);
	TestEqual(TEXT("Auto : préréglage"), ScannedSurfacesActive(), CurrentQuality() >= 1);
	return true;
}

#endif
