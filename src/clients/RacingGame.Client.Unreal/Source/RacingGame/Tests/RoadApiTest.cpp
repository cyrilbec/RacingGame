#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingHostApi.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingRoadApiTest, "RacingGame.Road.Api",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

bool FRacingRoadApiTest::RunTest(const FString& Parameters)
{
	bool bOk = true;
	bOk &= TestEqual(TEXT("version de l'API"), RG_API_VERSION, 25);
	bOk &= TestEqual(TEXT("taille de rg_host_options"), static_cast<int32>(sizeof(rg_host_options)), 112);
	bOk &= TestEqual(TEXT("taille du motif de refus de rapport"), static_cast<int32>(sizeof(rg_frame_view::gear_diagnostic)), 128);
	bOk &= TestEqual(TEXT("taille de rg_camera_anchors"), static_cast<int32>(sizeof(rg_camera_anchors)), 88);
	bOk &= TestEqual(TEXT("taille de rg_road_overlay_info"), static_cast<int32>(sizeof(rg_road_overlay_info)), 104);
	bOk &= TestEqual(TEXT("taille de rg_skid_point"), static_cast<int32>(sizeof(rg_skid_point)), 36);
	bOk &= TestEqual(TEXT("format de la gomme RGB8"), RG_TEXTURE_RGB8, 1);
	bOk &= TestEqual(TEXT("format de l'eau R8"), RG_TEXTURE_R8, 0);
	return bOk;
}

#endif
