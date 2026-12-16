#include "RacingGameStrict.h"
#include "RacingRenderQuality.h"
#include "RacingEnvironment.h"
#include "RacingRender.h"
#include "RacingRenderSettings.h"
#include "RacingLookLight.h"
#include "RacingPerf.h"
#include "RacingHostSettings.h"
#include "Misc/CommandLine.h"
#include "Misc/Parse.h"
#include "Components/PostProcessComponent.h"
#include "Components/InstancedStaticMeshComponent.h"
#include "Engine/GameViewportClient.h"
#include "Engine/Scene.h"
#include "Engine/World.h"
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
			int32 ReflectionLighting;              // préréglage UnrealReflectionLighting (contrat-reglages.md) : 0 cache, 1 reflets réels, 2 complet
			int32 ReflectionBounces;
			int32 RayReconstruction;               // préréglage UnrealRayReconstruction
			float SceneDetail, FinalGather, ReflectionQuality;
			int32 FrontLayer;                      // préréglage UnrealTranslucentReflections
			float CloudView, CloudShadow;
			float MotionBlur, Vignette, Grain;
			float GrassDensity;
			int32 RippleQuality;                   // contrat-pluie.md : 0 rien, 1 une octave d'anneaux, 2 deux
			int32 RoadEffects;                     // impacts et ruissellement
			int32 RainDrops;                       // contrat-particules.md (plan 51), « Préréglages »
			int32 MistPuffs;                       // brume
		};

		const FQualityRow Rows[4] = {
			{ 180, 0.f, 0, 1, 0, 1.f, 1.f, 1.f, 0, 0.5f, 0.5f,   0.f,  0.f,  0.f,   0.f,  0, 0, 4000, 128 },
			{ 120, 0.f, 0, 1, 0, 1.f, 1.f, 1.f, 0, 0.75f, 0.75f, 0.f,  0.f,  0.f,   0.5f, 1, 0, 8000, 256 },
			{  60, 1.f, 1, 2, 1, 1.f, 1.f, 1.f, 1, 1.f, 1.f,    0.f, 0.25f, 0.f,   1.f, 1, 1, 16000, 512 },
			{   0, 1.f, 1, 2, 1, 1.f, 1.f, 1.f, 1, 1.f, 1.f,    0.2f, 0.25f, 0.f,   1.5f, 2, 1, 32000, 512 },
		};
	}

	namespace { int32 GEffects = 0x3fffff; }
	void SetEffects(int32 Mask) { GEffects = Mask; }
	int32 EffectMask() { return GEffects; }
	bool EffectActive(int32 Bit) { return (GEffects >> Bit) & 1; }

	int32 CurrentQuality() { return GQuality; }
	bool MirageAllowed() { return PresetOrSetting(RG_HOST_RENDER_SETTING_UNREAL_HEAT_MIRAGE, GQuality >= 2 ? 1 : 0) > 0 && EffectActive(RG_HOST_RENDER_EFFECT_HEAT_HAZE); }
	float GrassDensity() { return EffectActive(RG_HOST_RENDER_EFFECT_SCATTER) ? Rows[GQuality].GrassDensity * float(Percent(RG_HOST_RENDER_SETTING_GRASS_DENSITY)) / 100.f : 0.f; }
	int32 RippleQuality() { return PresetOrSetting(RG_HOST_RENDER_SETTING_UNREAL_RAIN_RIPPLES, Rows[GQuality].RippleQuality); }
	int32 RoadEffects() { return PresetOrSetting(RG_HOST_RENDER_SETTING_UNREAL_ROAD_RAIN_EFFECTS, Rows[GQuality].RoadEffects); }
	int32 MaxRainDrops() { return PresetOrSetting(RG_HOST_RENDER_SETTING_UNREAL_RAIN_DROPS, Rows[GQuality].RainDrops); }
	int32 MaxMistPuffs() { return PresetOrSetting(RG_HOST_RENDER_SETTING_UNREAL_MIST_PUFFS, Rows[GQuality].MistPuffs); }
	int32 TreeWindDistanceCm()
	{
		static const int32 PresetMeters[4] = { 60, 80, 80, 100 };
		const int32 Meters = PresetOrSetting(RG_HOST_RENDER_SETTING_UNREAL_TREE_WIND_DISTANCE, PresetMeters[GQuality]);
		// Plafond des effets actifs : feuilles seules 60 m, troncs 150 m, branches fondues entre 120 et 180 m.
		const int32 CapCm = EffectActive(RG_HOST_RENDER_EFFECT_WIND_BRANCHES) ? 18000 : EffectActive(RG_HOST_RENDER_EFFECT_WIND_TREES) ? 15000 : 6000;
		return FMath::Min(Meters * 100, CapCm);
	}
	bool TreeShadowsAnimated() { return PresetOrSetting(RG_HOST_RENDER_SETTING_UNREAL_TREE_SHADOW_WIND, 0) != 0; }
	void PushInstanceChanges(UInstancedStaticMeshComponent& Component, bool bCountChanged)
	{
		// Recréer l'état de rendu reste obligatoire quand le nombre d'instances change (aucun proxy à zéro instance).
		if (bCountChanged || PresetOrSetting(RG_HOST_RENDER_SETTING_UNREAL_INSTANCE_UPDATE, 1) == 0) Component.MarkRenderStateDirty();
		else Component.MarkRenderInstancesDirty();
	}
	int32 LightPreset(int32 Setting)
	{
		const FQualityRow& R = Rows[GQuality];
		switch (Setting)
		{
		case RG_HOST_RENDER_SETTING_UNREAL_RAY_RECONSTRUCTION: return R.RayReconstruction;
		case RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_LIGHTING: return R.ReflectionLighting;
		case RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_BOUNCES: return R.ReflectionBounces;
		case RG_HOST_RENDER_SETTING_UNREAL_TRANSLUCENT_REFLECTIONS: return R.FrontLayer;
		default: return 0;
		}
	}

	void ApplyQuality(int32 Quality, ARacingEnvironment* Env)
	{
		GQuality = FMath::Clamp(Quality, 0, 3);
		const FQualityRow& R = Rows[GQuality];
		SetCVar(TEXT("r.Lumen.HardwareRayTracing"), R.HardwareRT);
		// Échelle et plafond d'images décidés par l'hôte (-1 : absents, rien n'est posé) ; plafond levé hors ligne.
		const int32 Scale = Decided(RG_HOST_RENDER_SETTING_RESOLUTION_SCALE);
		if (Scale > 0) SetCVar(TEXT("r.ScreenPercentage"), float(Scale));
		const int32 FpsCap = Decided(RG_HOST_RENDER_SETTING_FRAME_RATE_LIMIT);
		if (RacingPerf::IsOffline()) SetCVar(TEXT("t.MaxFPS"), 0.f);
		else if (FpsCap >= 0) SetCVar(TEXT("t.MaxFPS"), float(FpsCap));
		// Bas : la scalabilité moteur met r.SSR.Quality à 0 (reflets des flaques, contrat-pluie.md).
		if (GQuality == 0) SetCVarOptional(TEXT("r.SSR.Quality"), 2.f);
		// DLSS (plugin facultatif) : Qualité = 67 %, DLAA = 100 % ; sans plugin, r.ScreenPercentage reste servi par TSR.
		SetCVarOptional(TEXT("r.NGX.DLSS.Enable"), 1.f);
		// Reconstruction de rayons (DLSS-RR) : UnrealRayReconstruction, appliqué par ApplySettings (RacingLookLight.cpp).
		// Source de la génération d'images : -rgfg= > réglage de l'hôte (hors Auto) > URacingHostSettings.
		int32 FrameGen = GetDefault<URacingHostSettings>()->FrameGeneration;
		const int32 FrameGenSetting = Setting(RG_HOST_RENDER_SETTING_UNREAL_FRAME_GENERATION);
		if (FrameGenSetting >= 0) FrameGen = FrameGenSetting;
		FParse::Value(FCommandLine::Get(), TEXT("-rgfg="), FrameGen);
		const bool bFrameGen = FrameGen >= 2 && FrameGen <= 4;
		SetCVarOptional(TEXT("r.Streamline.DLSSG.FramesToGenerate"), bFrameGen ? float(FrameGen - 1) : 1.f);
		SetCVarOptional(TEXT("r.Streamline.DLSSG.Enable"), bFrameGen ? 1.f : 0.f);
		if (Env && Env->Clouds)
		{
			Env->Clouds->SetVisibility(EffectActive(RG_HOST_RENDER_EFFECT_VOLUMETRIC_CLOUDS));
			Env->Clouds->SetViewSampleCountScale(PresetOrSetting(RG_HOST_RENDER_SETTING_UNREAL_CLOUD_DETAIL, FMath::RoundToInt(R.CloudView * 100.f)) / 100.f);
			Env->Clouds->SetShadowViewSampleCountScale(PresetOrSetting(RG_HOST_RENDER_SETTING_UNREAL_CLOUD_SHADOW_DETAIL, FMath::RoundToInt(R.CloudShadow * 100.f)) / 100.f);
		}
		if (Env && Env->Sun) Env->Sun->bCastCloudShadows = EffectActive(RG_HOST_RENDER_EFFECT_CLOUD_SHADOWS);
		if (Env && Env->Fog)
		{
			const bool bMainFog = EffectActive(RG_HOST_RENDER_EFFECT_VOLUMETRIC_FOG);
			// Le composant fournit le volume aux captures qui le forcent. Chaque vue choisit de l'afficher.
			Env->Fog->SetVolumetricFog(bMainFog || Setting(RG_HOST_RENDER_SETTING_UNREAL_MIRROR_VOLUMETRIC_FOG) == 1);
			if (UGameViewportClient* Viewport = Env->GetWorld()->GetGameViewport())
				Viewport->EngineShowFlags.SetVolumetricFog(bMainFog);
		}
		if (Env && Env->Post)
		{
			FPostProcessSettings& S = Env->Post->Settings;
			// Mode d'éclairage et rebonds des reflets : ApplySettings -> ApplyLight (RacingLookLight.cpp).
			S.bOverride_LumenSceneDetail = true;
			const int32 LumenDetail = Setting(RG_HOST_RENDER_SETTING_UNREAL_LUMEN_DETAIL);   // % : remplace les trois finesses du préréglage
			S.LumenSceneDetail = LumenDetail >= 0 ? LumenDetail / 100.f : R.SceneDetail;
			S.bOverride_LumenFinalGatherQuality = true;
			S.LumenFinalGatherQuality = LumenDetail >= 0 ? LumenDetail / 100.f : R.FinalGather;
			S.bOverride_LumenReflectionQuality = true;
			S.LumenReflectionQuality = LumenDetail >= 0 ? LumenDetail / 100.f : R.ReflectionQuality;
			// Bas : sans reflets Lumen, les réflexions d'écran ne sortent que si la méthode les désigne.
			S.ReflectionMethod = PresetOrSetting(RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_METHOD, GQuality == 0 ? 0 : 1) == 0 ? EReflectionMethod::ScreenSpace : EReflectionMethod::Lumen;
			S.bOverride_MotionBlurAmount = true;
			const float MotionBlur = PresetOrSetting(RG_HOST_RENDER_SETTING_UNREAL_MOTION_BLUR_AMOUNT, FMath::RoundToInt(R.MotionBlur * 100.f)) / 100.f;
			S.MotionBlurAmount = EffectActive(RG_HOST_RENDER_EFFECT_MOTION_BLUR) ? MotionBlur : 0.f;
			S.bOverride_VignetteIntensity = true;
			const float Vignette = PresetOrSetting(RG_HOST_RENDER_SETTING_UNREAL_VIGNETTE, R.Vignette > 0.f ? 1 : 0) > 0 ? Env->RenderLook.Vignette : 0.f;
			S.VignetteIntensity = EffectActive(RG_HOST_RENDER_EFFECT_FILM_FINISH) ? Vignette : 0.f;
			S.bOverride_FilmGrainIntensity = true;
			S.FilmGrainIntensity = EffectActive(RG_HOST_RENDER_EFFECT_FILM_FINISH) ? R.Grain : 0.f;
			// Exposition automatique coupée : bornes confondues (exposition fixe).
			S.AutoExposureMinBrightness = EffectActive(RG_HOST_RENDER_EFFECT_AUTO_EXPOSURE) ? 10.f : 12.75f;
			S.AutoExposureMaxBrightness = EffectActive(RG_HOST_RENDER_EFFECT_AUTO_EXPOSURE) ? 15.5f : 12.75f;
			// Étalonnage coupé : contraste et gains neutres (la saturation météo est neutralisée par Tick).
			const bool bGrade = EffectActive(RG_HOST_RENDER_EFFECT_COLOR_GRADE);
			const float Contrast = bGrade ? Env->RenderLook.Contrast : 1.f;
			S.ColorContrast = FVector4(Contrast, Contrast, Contrast, 1.f);
			S.ColorGainShadows = bGrade ? FVector4(0.98f, 1.00f, 1.03f, 1.f) : FVector4(1.f, 1.f, 1.f, 1.f);
			S.ColorGainHighlights = bGrade ? FVector4(1.03f, 1.00f, 0.97f, 1.f) : FVector4(1.f, 1.f, 1.f, 1.f);
			S.bOverride_AmbientOcclusionIntensity = true;
			S.AmbientOcclusionIntensity = EffectActive(RG_HOST_RENDER_EFFECT_SSAO) ? 0.5f : 0.f;
			S.bOverride_ScreenSpaceReflectionIntensity = true;
			S.ScreenSpaceReflectionIntensity = EffectActive(RG_HOST_RENDER_EFFECT_SSR) ? 100.f : 0.f;
		}
		ApplySettings(Env);
		RacingPerf::Apply(GQuality, R.TargetFps, Env);
		UE_LOG(LogRacingRender, Log, TEXT("RG_RENDER qualite=%d cible=%d ondulations=%d effets_route=%d effets=0x%x"), GQuality, R.TargetFps, R.RippleQuality, R.RoadEffects, GEffects);
		LogState();
	}
}
