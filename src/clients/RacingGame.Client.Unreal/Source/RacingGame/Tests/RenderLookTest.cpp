#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingVehicleScene.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingRenderLookParseTest, "RacingGame.Render.LookParse",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

/** look.render.unreal de la description de spéciale : bloc lu, clé absente = valeur par défaut, autre moteur ignoré, JSON illisible refusé. */
bool FRacingRenderLookParseTest::RunTest(const FString& Parameters)
{
	RacingStageScene::FRenderLook Look;
	const RacingStageScene::FRenderLook Defaults;
	TestTrue(TEXT("bloc complet lu"), RacingStageScene::ParseRenderLook(TEXT("{\"look\":{\"render\":{\"godot\":{\"vignette\":0.9},\"unreal\":{\"exposureEv\":0.5,\"skyLuminance\":3,\"toneSlope\":0.7,\"toneToe\":0.2,\"contrast\":1.1,\"shadowContrast\":0.5,\"vignette\":0.3}}}}"), Look));
	TestEqual(TEXT("exposureEv"), Look.ExposureEv, 0.5f);
	TestEqual(TEXT("skyLuminance"), Look.SkyLuminance, 3.f);
	TestEqual(TEXT("toneSlope"), Look.ToneSlope, 0.7f);
	TestEqual(TEXT("toneToe"), Look.ToneToe, 0.2f);
	TestEqual(TEXT("contrast"), Look.Contrast, 1.1f);
	TestEqual(TEXT("shadowContrast"), Look.ShadowContrast, 0.5f);
	TestEqual(TEXT("vignette : bloc unreal, pas godot"), Look.Vignette, 0.3f);

	TestTrue(TEXT("clé absente"), RacingStageScene::ParseRenderLook(TEXT("{\"look\":{\"render\":{\"unreal\":{\"vignette\":0.2}}}}"), Look));
	TestEqual(TEXT("vignette lue"), Look.Vignette, 0.2f);
	TestEqual(TEXT("skyLuminance par défaut"), Look.SkyLuminance, Defaults.SkyLuminance);
	TestEqual(TEXT("toneToe par défaut"), Look.ToneToe, Defaults.ToneToe);

	TestTrue(TEXT("sans look.render"), RacingStageScene::ParseRenderLook(TEXT("{\"look\":{\"exposure\":0.95}}"), Look));
	TestEqual(TEXT("tout par défaut"), Look.ShadowContrast, Defaults.ShadowContrast);
	TestFalse(TEXT("JSON illisible"), RacingStageScene::ParseRenderLook(TEXT("{"), Look));
	return true;
}

#endif
