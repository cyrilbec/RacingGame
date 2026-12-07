#include "RacingGameStrict.h"
#include "RacingRenderQuality.h"
#include "RacingEnvironment.h"
#include "RacingRender.h"
#include "RacingHostSettings.h"
#include "Misc/CommandLine.h"
#include "Misc/Parse.h"
#include "Components/PostProcessComponent.h"
#include "Engine/Scene.h"
#include "Components/VolumetricCloudComponent.h"
#include "Components/DirectionalLightComponent.h"
#include "Components/ExponentialHeightFogComponent.h"

namespace RacingRender
{
	namespace
	{
		int32 GQuality = 2;

		struct FQualityRow
		{
			int32 TargetFps;                       // 0 = aucune
			float HardwareRT;
			ELumenRayLightingModeOverride RayMode;
			int32 ReflectionBounces;
			float SceneDetail, FinalGather, ReflectionQuality;
			float FrontLayer;
			float ScreenPercentage;
			float CloudView, CloudShadow;
			float MotionBlur, Vignette, Grain;
			float GrassDensity;
			int32 RippleQuality;                   // contrat-pluie.md : 0 rien, 1 une octave d'anneaux, 2 deux
			int32 RoadEffects;                     // impacts et ruissellement
			int32 RainDrops;                       // contrat-particules.md (plan 51), « Préréglages »
			int32 SprayParticles;                  // gerbes, toutes roues
			int32 MistPuffs;                       // brume
			int32 TireEmissions;                   // émissions des pneus, toutes roues (contrat-particules.md, « Préréglages »)
		};

		const FQualityRow Rows[4] = {
			{ 180, 0.f, ELumenRayLightingModeOverride::Default,                    1, 1.f, 1.f, 1.f, 0.f,  67.f, 0.5f, 0.5f,   0.f,  0.f,  0.f,   0.f,  0, 0, 4000, 2000, 128, 300 },
			{ 120, 0.f, ELumenRayLightingModeOverride::Default,                    1, 1.f, 1.f, 1.f, 0.f,  67.f, 0.75f, 0.75f, 0.f,  0.f,  0.f,   0.5f, 1, 0, 8000, 4000, 256, 600 },
			{  60, 1.f, ELumenRayLightingModeOverride::SurfaceCache,               1, 1.f, 1.f, 1.f, 0.f, 100.f, 1.f, 1.f,    0.f, 0.25f, 0.f,   1.f, 1, 1, 16000, 7000, 512, 1200 },
			{   0, 1.f, ELumenRayLightingModeOverride::HitLightingForReflections,  2, 2.f, 2.f, 2.f, 1.f, 100.f, 2.f, 1.f,    0.2f, 0.25f, 0.f,   1.5f, 2, 1, 32000, 14000, 512, 2400 },
		};
	}

	namespace { int32 GEffects = 0x3fffff; }
	void SetEffects(int32 Mask) { GEffects = Mask; }
	int32 EffectMask() { return GEffects; }
	bool EffectActive(int32 Bit) { return (GEffects >> Bit) & 1; }

	int32 CurrentQuality() { return GQuality; }
	bool MirageAllowed() { return GQuality >= 2 && EffectActive(FxHeatHaze); }
	float GrassDensity() { return EffectActive(FxScatter) ? Rows[GQuality].GrassDensity : 0.f; }
	int32 RippleQuality() { return Rows[GQuality].RippleQuality; }
	int32 RoadEffects() { return Rows[GQuality].RoadEffects; }
	int32 MaxRainDrops() { return Rows[GQuality].RainDrops; }
	int32 MaxSprayParticles() { return Rows[GQuality].SprayParticles; }
	int32 MaxMistPuffs() { return Rows[GQuality].MistPuffs; }
	int32 MaxTireEmissions() { return Rows[GQuality].TireEmissions; }

	void ApplyQuality(int32 Quality, ARacingEnvironment* Env)
	{
		GQuality = FMath::Clamp(Quality, 0, 3);
		const FQualityRow& R = Rows[GQuality];
		SetCVar(TEXT("r.Lumen.HardwareRayTracing"), R.HardwareRT);
		SetCVar(TEXT("r.Lumen.TranslucencyReflections.FrontLayer.Enable"), R.FrontLayer);
		SetCVar(TEXT("r.ScreenPercentage"), R.ScreenPercentage);
		// Bas : la scalabilité moteur met r.SSR.Quality à 0 (reflets des flaques, contrat-pluie.md).
		if (GQuality == 0) SetCVarOptional(TEXT("r.SSR.Quality"), 2.f);
		// DLSS (plugin facultatif) : Qualité = 67 %, DLAA = 100 % ; sans plugin, r.ScreenPercentage reste servi par TSR.
		SetCVarOptional(TEXT("r.NGX.DLSS.Enable"), 1.f);
		// Reconstruction de rayons : documentation du plugin muette sur Lumen, laissée coupée.
		SetCVarOptional(TEXT("r.NGX.DLSS.DenoiserMode"), 0.f);
		int32 FrameGen = GetDefault<URacingHostSettings>()->FrameGeneration;
		FParse::Value(FCommandLine::Get(), TEXT("-rgfg="), FrameGen);
		const bool bFrameGen = FrameGen >= 2 && FrameGen <= 4;
		SetCVarOptional(TEXT("r.Streamline.DLSSG.FramesToGenerate"), bFrameGen ? float(FrameGen - 1) : 1.f);
		SetCVarOptional(TEXT("r.Streamline.DLSSG.Enable"), bFrameGen ? 1.f : 0.f);
		SetCVarOptional(TEXT("t.Streamline.Reflex.Enable"), bFrameGen ? 1.f : 0.f);
		if (Env && Env->Clouds)
		{
			Env->Clouds->SetVisibility(EffectActive(FxVolumetricClouds));
			Env->Clouds->SetViewSampleCountScale(R.CloudView);
			Env->Clouds->SetShadowViewSampleCountScale(R.CloudShadow);
		}
		if (Env && Env->Sun) Env->Sun->bCastCloudShadows = EffectActive(FxCloudShadows);
		if (Env && Env->Fog) Env->Fog->SetVolumetricFog(EffectActive(FxVolumetricFog));
		if (Env && Env->Post)
		{
			FPostProcessSettings& S = Env->Post->Settings;
			S.bOverride_LumenRayLightingMode = true;
			S.LumenRayLightingMode = R.RayMode;
			S.bOverride_LumenMaxReflectionBounces = true;
			S.LumenMaxReflectionBounces = R.ReflectionBounces;
			S.bOverride_LumenSceneDetail = true;
			S.LumenSceneDetail = R.SceneDetail;
			S.bOverride_LumenFinalGatherQuality = true;
			S.LumenFinalGatherQuality = R.FinalGather;
			S.bOverride_LumenReflectionQuality = true;
			S.LumenReflectionQuality = R.ReflectionQuality;
			// Bas : sans reflets Lumen, les réflexions d'écran ne sortent que si la méthode les désigne.
			S.ReflectionMethod = GQuality == 0 ? EReflectionMethod::ScreenSpace : EReflectionMethod::Lumen;
			S.bOverride_MotionBlurAmount = true;
			S.MotionBlurAmount = EffectActive(FxMotionBlur) ? R.MotionBlur : 0.f;
			S.bOverride_VignetteIntensity = true;
			S.VignetteIntensity = EffectActive(FxFilmFinish) ? R.Vignette : 0.f;
			S.bOverride_FilmGrainIntensity = true;
			S.FilmGrainIntensity = EffectActive(FxFilmFinish) ? R.Grain : 0.f;
			// Exposition automatique coupée : bornes confondues (exposition fixe).
			S.AutoExposureMinBrightness = EffectActive(FxAutoExposure) ? 10.f : 12.75f;
			S.AutoExposureMaxBrightness = EffectActive(FxAutoExposure) ? 15.5f : 12.75f;
			// Étalonnage coupé : contraste et gains neutres (la saturation météo est neutralisée par Tick).
			const bool bGrade = EffectActive(FxColorGrade);
			S.ColorContrast = bGrade ? FVector4(1.06f, 1.06f, 1.06f, 1.f) : FVector4(1.f, 1.f, 1.f, 1.f);
			S.ColorGainShadows = bGrade ? FVector4(0.98f, 1.00f, 1.03f, 1.f) : FVector4(1.f, 1.f, 1.f, 1.f);
			S.ColorGainHighlights = bGrade ? FVector4(1.03f, 1.00f, 0.97f, 1.f) : FVector4(1.f, 1.f, 1.f, 1.f);
			S.bOverride_AmbientOcclusionIntensity = true;
			S.AmbientOcclusionIntensity = EffectActive(FxSsao) ? 0.5f : 0.f;
			S.bOverride_ScreenSpaceReflectionIntensity = true;
			S.ScreenSpaceReflectionIntensity = EffectActive(FxSsr) ? 100.f : 0.f;
		}
		UE_LOG(LogRacingRender, Log, TEXT("RG_RENDER qualite=%d cible=%d ondulations=%d effets_route=%d effets=0x%x"), GQuality, R.TargetFps, R.RippleQuality, R.RoadEffects, GEffects);
		LogState();
	}
}
