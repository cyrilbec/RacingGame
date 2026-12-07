#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingRender.h"
#include "../RacingRenderQuality.h"
#include "../RacingRenderSettings.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingRenderSettingsTest, "RacingGame.Render.Settings",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

/** Les surcharges passent après la table du préréglage ; tout à Auto, la ligne du préréglage revient (contrat-unreal.md). */
bool FRacingRenderSettingsTest::RunTest(const FString& Parameters)
{
	using namespace RacingRender;
	const int32 Quality = CurrentQuality();
	SetSetting(RG_HOST_RENDER_SETTING_RESOLUTION_SCALE, 77);
	SetSetting(RG_HOST_RENDER_SETTING_UNREAL_ANTI_ALIASING, 2);
	SetSetting(RG_HOST_RENDER_SETTING_SHADOW_QUALITY, 1);
	ApplyQuality(2, nullptr);
	TestEqual(TEXT("r.ScreenPercentage surchargé"), GetCVar(TEXT("r.ScreenPercentage"), -1.f), 77.f);
	TestEqual(TEXT("r.AntiAliasingMethod surchargé"), GetCVar(TEXT("r.AntiAliasingMethod"), -1.f), 2.f);
	TestEqual(TEXT("sg.ShadowQuality surchargé"), GetCVar(TEXT("sg.ShadowQuality"), -1.f), 1.f);

	for (int32 Id = 0; Id <= RG_HOST_RENDER_SETTING_PARTICLE_SOFT_FADE; ++Id) SetSetting(Id, RG_RENDER_AUTO);
	ApplyQuality(2, nullptr);
	TestEqual(TEXT("r.ScreenPercentage du préréglage Haut"), GetCVar(TEXT("r.ScreenPercentage"), -1.f), 100.f);
	ApplyQuality(Quality, nullptr);
	return true;
}

#endif
