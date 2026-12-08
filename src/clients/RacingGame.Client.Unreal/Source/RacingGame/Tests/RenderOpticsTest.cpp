#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingLookOptics.h"
#include "../RacingRender.h"
#include "../RacingRenderQuality.h"
#include "../RacingRenderSettings.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingRenderOpticsTest, "RacingGame.Render.Optics",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

/** Optique et atmosphère (contrat-unreal.md, prompt 05) : chaque choix pose la propriété ou la variable du contrat ; Auto = préréglage. */
bool FRacingRenderOpticsTest::RunTest(const FString& Parameters)
{
	using namespace RacingRender;
	FPostProcessSettings S;

	// Effets d'objectif.
	const float Fringe[3] = { 0.f, 0.6f, 1.5f }, Flare[3] = { 0.f, 0.25f, 0.6f };
	for (int32 V = 0; V < 3; ++V)
	{
		ApplyOpticsTo(&S, RG_HOST_RENDER_SETTING_LENS_EFFECTS, V);
		TestTrue(*FString::Printf(TEXT("objectif %d"), V), S.bOverride_SceneFringeIntensity && S.SceneFringeIntensity == Fringe[V]
			&& S.bOverride_LensFlareIntensity && S.LensFlareIntensity == Flare[V] && S.LensFlareBokehSize == 3.f && S.LensFlareThreshold == 8.f);
	}

	// Halo : standard / convolution.
	ApplyOpticsTo(&S, RG_HOST_RENDER_SETTING_UNREAL_BLOOM_METHOD, 1);
	TestTrue(TEXT("convolution"), S.bOverride_BloomMethod && S.BloomMethod == EBloomMethod::BM_FFT && S.BloomConvolutionScatterDispersion == 1.f);
	ApplyOpticsTo(&S, RG_HOST_RENDER_SETTING_UNREAL_BLOOM_METHOD, 0);
	TestTrue(TEXT("standard"), S.BloomMethod == EBloomMethod::BM_SOG);

	// Brouillard volumétrique.
	const float Pixel[4] = { 16.f, 8.f, 8.f, 4.f }, DepthZ[4] = { 64.f, 64.f, 128.f, 128.f };
	for (int32 V = 0; V < 4; ++V)
	{
		ApplyOpticsTo(nullptr, RG_HOST_RENDER_SETTING_VOLUMETRIC_FOG_QUALITY, V);
		TestEqual(*FString::Printf(TEXT("grille %d"), V), GetCVar(TEXT("r.VolumetricFog.GridPixelSize"), -1.f), Pixel[V]);
		TestEqual(*FString::Printf(TEXT("profondeur %d"), V), GetCVar(TEXT("r.VolumetricFog.GridSizeZ"), -1.f), DepthZ[V]);
	}

	// Profondeur de champ : ralenti, vue intérieure (choix 2 seulement), sinon coupée.
	FPostProcessSettings D;
	UpdateDepthOfFieldTo(D, 1, true, false, 1234.f);
	TestTrue(TEXT("ralenti"), D.bOverride_DepthOfFieldFocalDistance && D.DepthOfFieldFocalDistance == 1234.f && D.DepthOfFieldFstop == 2.8f);
	UpdateDepthOfFieldTo(D, 1, false, true, 0.f);
	TestFalse(TEXT("intérieur, choix 1 : coupée"), D.bOverride_DepthOfFieldFocalDistance);
	UpdateDepthOfFieldTo(D, 2, false, true, 0.f);
	TestTrue(TEXT("intérieur, choix 2"), D.bOverride_DepthOfFieldFocalDistance && D.DepthOfFieldFocalDistance == 3000.f && D.DepthOfFieldFstop == 4.f);
	UpdateDepthOfFieldTo(D, 0, true, true, 500.f);
	TestTrue(TEXT("coupée"), !D.bOverride_DepthOfFieldFocalDistance && !D.bOverride_DepthOfFieldFstop && D.DepthOfFieldFstop == 32.f);

	// Préréglages (Auto).
	const int32 Quality = CurrentQuality();
	ApplyQuality(3, nullptr);
	TestEqual(TEXT("Ultra : objectif marqué"), OpticsPreset(RG_HOST_RENDER_SETTING_LENS_EFFECTS), 2);
	TestEqual(TEXT("Ultra : brouillard"), OpticsPreset(RG_HOST_RENDER_SETTING_VOLUMETRIC_FOG_QUALITY), 3);
	ApplyQuality(0, nullptr);
	TestEqual(TEXT("Bas : halo standard"), OpticsPreset(RG_HOST_RENDER_SETTING_UNREAL_BLOOM_METHOD), 0);
	TestEqual(TEXT("Bas : profondeur coupée"), OpticsPreset(RG_HOST_RENDER_SETTING_DEPTH_OF_FIELD), 0);
	ApplyQuality(Quality, nullptr);
	return true;
}

#endif
