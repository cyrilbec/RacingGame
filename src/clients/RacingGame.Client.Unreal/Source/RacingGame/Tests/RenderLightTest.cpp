#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingLookLight.h"
#include "../RacingRender.h"
#include "../RacingRenderQuality.h"
#include "../RacingRenderSettings.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingRenderLightTest, "RacingGame.Render.Light",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

/** Reflets et débruitage (contrat-unreal.md, prompt 03) : chaque choix pose la variable ou la propriété du contrat ; Auto = préréglage. */
bool FRacingRenderLightTest::RunTest(const FString& Parameters)
{
	using namespace RacingRender;
	const int32 Quality = CurrentQuality();
	ApplyQuality(2, nullptr);   // Haut : le mode d'éclairage n'est pas ignoré

	FPostProcessSettings S;
	// Reflets réels / complet / cache de surface.
	ApplyLightTo(&S, RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_LIGHTING, 0);
	TestTrue(TEXT("cache de surface"), S.bOverride_LumenRayLightingMode && S.LumenRayLightingMode == ELumenRayLightingModeOverride::SurfaceCache);
	ApplyLightTo(&S, RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_LIGHTING, 1);
	TestTrue(TEXT("reflets réels"), S.LumenRayLightingMode == ELumenRayLightingModeOverride::HitLightingForReflections);
	ApplyLightTo(&S, RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_LIGHTING, 2);
	TestTrue(TEXT("éclairage complet"), S.LumenRayLightingMode == ELumenRayLightingModeOverride::HitLighting);
	if (IConsoleManager::Get().FindConsoleVariable(TEXT("r.Lumen.HardwareRayTracing.HitLighting.Allowed")))
		TestEqual(TEXT("HitLighting.Allowed"), GetCVar(TEXT("r.Lumen.HardwareRayTracing.HitLighting.Allowed"), -1.f), 1.f);

	// Rebonds.
	for (int32 B : { 1, 2, 4 })
	{
		ApplyLightTo(&S, RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_BOUNCES, B);
		TestTrue(*FString::Printf(TEXT("rebonds %d"), B), S.bOverride_LumenMaxReflectionBounces && S.LumenMaxReflectionBounces == B);
	}

	// Vitrages.
	const TCHAR* Front = TEXT("r.Lumen.TranslucencyReflections.FrontLayer.Enable");
	ApplyLightTo(nullptr, RG_HOST_RENDER_SETTING_UNREAL_TRANSLUCENT_REFLECTIONS, 1);
	TestEqual(TEXT("vitrages actifs"), GetCVar(Front, -1.f), 1.f);
	ApplyLightTo(nullptr, RG_HOST_RENDER_SETTING_UNREAL_TRANSLUCENT_REFLECTIONS, 0);
	TestEqual(TEXT("vitrages coupés"), GetCVar(Front, -1.f), 0.f);

	// Débruitage : actif seulement si DLSS l'est.
	const TCHAR* Denoiser = TEXT("r.NGX.DLSS.DenoiserMode");
	if (IConsoleManager::Get().FindConsoleVariable(Denoiser))
	{
		const float Dlss = GetCVar(TEXT("r.NGX.DLSS.Enable"), 0.f) > 0.5f ? 1.f : 0.f;
		ApplyLightTo(nullptr, RG_HOST_RENDER_SETTING_UNREAL_RAY_RECONSTRUCTION, 1);
		TestEqual(TEXT("débruitage actif (si DLSS)"), GetCVar(Denoiser, -1.f), Dlss);
		ApplyLightTo(nullptr, RG_HOST_RENDER_SETTING_UNREAL_RAY_RECONSTRUCTION, 0);
		TestEqual(TEXT("débruitage coupé"), GetCVar(Denoiser, -1.f), 0.f);
	}

	// Préréglages par ApplyQuality (réglages à Auto).
	for (int32 Id : { RG_HOST_RENDER_SETTING_UNREAL_RAY_RECONSTRUCTION, RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_LIGHTING,
		RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_BOUNCES, RG_HOST_RENDER_SETTING_UNREAL_TRANSLUCENT_REFLECTIONS })
		SetSetting(Id, RG_RENDER_AUTO);
	ApplyQuality(3, nullptr);
	TestEqual(TEXT("Ultra : rebonds"), LightPreset(RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_BOUNCES), 2);
	TestEqual(TEXT("Ultra : éclairage"), LightPreset(RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_LIGHTING), 1);
	TestEqual(TEXT("Ultra : vitrages"), GetCVar(Front, -1.f), 1.f);
	ApplyQuality(1, nullptr);
	TestEqual(TEXT("Moyen : vitrages"), GetCVar(Front, -1.f), 0.f);
	TestEqual(TEXT("Moyen : rebonds"), LightPreset(RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_BOUNCES), 1);
	ApplyQuality(Quality, nullptr);
	return true;
}

#endif
