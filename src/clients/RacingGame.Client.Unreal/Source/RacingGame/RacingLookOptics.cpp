#include "RacingGameStrict.h"
#include "RacingLookOptics.h"
#include "RacingRender.h"
#include "RacingRenderQuality.h"
#include "RacingRenderSettings.h"
#include "RacingEnvironment.h"
#include "Components/PostProcessComponent.h"
#include "Components/DirectionalLightComponent.h"

namespace RacingRender
{
	namespace
	{
		// Préréglages Bas / Moyen / Haut / Ultra (contrat-reglages.md).
		int32 Pick(const int32 (&Row)[4]) { return Row[FMath::Clamp(CurrentQuality(), 0, 3)]; }
	}

	int32 OpticsPreset(int32 Setting)
	{
		static const int32 Lens[4] = { 0, 1, 1, 2 };
		static const int32 Bloom[4] = { 0, 0, 1, 1 };
		static const int32 Dof[4] = { 0, 1, 2, 2 };
		static const int32 Fog[4] = { 0, 1, 2, 3 };
		static const int32 Shafts[4] = { 0, 1, 1, 1 };
		switch (Setting)
		{
		case RG_HOST_RENDER_SETTING_LENS_EFFECTS: return Pick(Lens);
		case RG_HOST_RENDER_SETTING_UNREAL_BLOOM_METHOD: return Pick(Bloom);
		case RG_HOST_RENDER_SETTING_DEPTH_OF_FIELD: return Pick(Dof);
		case RG_HOST_RENDER_SETTING_VOLUMETRIC_FOG_QUALITY: return Pick(Fog);
		case RG_HOST_RENDER_SETTING_LIGHT_SHAFTS: return Pick(Shafts);
		default: return 0;
		}
	}

	bool IsOpticsSetting(int32 Setting)
	{
		return Setting == RG_HOST_RENDER_SETTING_LENS_EFFECTS
			|| Setting == RG_HOST_RENDER_SETTING_UNREAL_BLOOM_METHOD
			|| Setting == RG_HOST_RENDER_SETTING_VOLUMETRIC_FOG_QUALITY
			|| Setting == RG_HOST_RENDER_SETTING_LIGHT_SHAFTS;
	}

	void ApplyOpticsTo(FPostProcessSettings* S, int32 Setting, int32 Value)
	{
		const int32 V = Value < 0 ? OpticsPreset(Setting) : Value;
		switch (Setting)
		{
		case RG_HOST_RENDER_SETTING_LENS_EFFECTS:
			if (S)
			{
				static const float Fringe[3] = { 0.f, 0.2f, 0.5f };
				static const float Flare[3] = { 0.f, 0.25f, 0.6f };
				const int32 I = FMath::Clamp(V, 0, 2);
				S->bOverride_SceneFringeIntensity = true;
				S->SceneFringeIntensity = Fringe[I];
				S->bOverride_LensFlareIntensity = true;
				S->LensFlareIntensity = Flare[I];
				S->bOverride_LensFlareBokehSize = true;
				S->LensFlareBokehSize = 3.f;
				S->bOverride_LensFlareThreshold = true;
				S->LensFlareThreshold = 8.f;
			}
			break;
		case RG_HOST_RENDER_SETTING_UNREAL_BLOOM_METHOD:
			if (S)
			{
				// Sonde S3 : noyau par défaut du moteur (BloomConvolutionTexture non surchargée), BloomIntensity inchangé.
				S->bOverride_BloomMethod = true;
				S->BloomMethod = V == 1 ? EBloomMethod::BM_FFT : EBloomMethod::BM_SOG;
				S->bOverride_BloomConvolutionScatterDispersion = true;
				S->BloomConvolutionScatterDispersion = 1.f;
			}
			break;
		case RG_HOST_RENDER_SETTING_VOLUMETRIC_FOG_QUALITY:
		{
			static const float Pixel[4] = { 16.f, 8.f, 8.f, 4.f };
			static const float DepthZ[4] = { 64.f, 64.f, 128.f, 128.f };
			const int32 I = FMath::Clamp(V, 0, 3);
			SetCVar(TEXT("r.VolumetricFog.GridPixelSize"), Pixel[I]);
			SetCVar(TEXT("r.VolumetricFog.GridSizeZ"), DepthZ[I]);
			break;
		}
		default: break;
		}
	}

	void ApplyOptics(int32 Setting, int32 Value, ARacingEnvironment* Env)
	{
		if (Setting == RG_HOST_RENDER_SETTING_LIGHT_SHAFTS)
		{
			// VolumetricFog coupé : ni brouillard ni rayons (contrat-reglages.md).
			const int32 V = Value < 0 ? OpticsPreset(Setting) : Value;
			const bool bOn = V > 0 && EffectActive(RG_HOST_RENDER_EFFECT_VOLUMETRIC_FOG);
			if (Env && Env->Sun)
			{
				Env->Sun->SetEnableLightShaftBloom(bOn);
				if (bOn)
				{
					Env->Sun->SetBloomScale(0.2f);
					Env->Sun->SetBloomThreshold(8.f);
				}
				Env->Sun->SetVolumetricScatteringIntensity(bOn ? 1.5f : 1.f);
			}
			return;
		}
		ApplyOpticsTo(Env && Env->Post ? &Env->Post->Settings : nullptr, Setting, Value);
	}

	void UpdateDepthOfFieldTo(FPostProcessSettings& S, int32 Value, bool bReplay, bool bInterior, float FocusCm)
	{
		const int32 V = Value < 0 ? OpticsPreset(RG_HOST_RENDER_SETTING_DEPTH_OF_FIELD) : Value;
		if (bReplay && V >= 1)
		{
			S.bOverride_DepthOfFieldFocalDistance = true;
			S.DepthOfFieldFocalDistance = FMath::Max(FocusCm, 1.f);
			S.bOverride_DepthOfFieldFstop = true;
			S.DepthOfFieldFstop = 2.8f;
		}
		else if (bInterior && V == 2)
		{
			S.bOverride_DepthOfFieldFocalDistance = true;
			S.DepthOfFieldFocalDistance = 3000.f;
			S.bOverride_DepthOfFieldFstop = true;
			S.DepthOfFieldFstop = 4.f;
		}
		else
		{
			S.DepthOfFieldFstop = 32.f;
			S.bOverride_DepthOfFieldFocalDistance = false;
			S.bOverride_DepthOfFieldFstop = false;
		}
	}

	void UpdatePhotoTo(FPostProcessSettings& S, float BaseExposureEv, bool bActive, float FNumber, float FocusMeters, float ExposureEv, float NearSharpMeters, float FarSharpMeters)
	{
		S.bOverride_AutoExposureBias = true;
		S.AutoExposureBias = BaseExposureEv + (bActive ? ExposureEv : 0.f);   // le mode photo s'ajoute à la base
		S.bOverride_DepthOfFieldSensorWidth = bActive;
		if (!bActive) return;
		S.DepthOfFieldSensorWidth = 36.f;
		S.bOverride_DepthOfFieldFocalDistance = true;
		S.DepthOfFieldFocalDistance = FMath::Max(FocusMeters * 100.f, 1.f);
		S.bOverride_DepthOfFieldFstop = true;
		S.DepthOfFieldFstop = FMath::Max(FNumber, 0.1f);
		// Zone nette publiée par l'hôte (plan net entre proche et lointain, en m) : région focale du flou, valeurs lues telles quelles.
		S.bOverride_DepthOfFieldFocalRegion = true;
		S.DepthOfFieldFocalRegion = FMath::Max(FarSharpMeters - NearSharpMeters, 0.f) * 100.f;
	}

	void UpdatePhoto(ARacingEnvironment* Env, bool bActive, float FNumber, float FocusMeters, float ExposureEv, float NearSharpMeters, float FarSharpMeters)
	{
		if (Env && Env->Post) UpdatePhotoTo(Env->Post->Settings, Env->RenderLook.ExposureEv, bActive, FNumber, FocusMeters, ExposureEv, NearSharpMeters, FarSharpMeters);
	}

	void UpdateDepthOfField(ARacingEnvironment* Env, int32 Value, bool bReplay, bool bInterior, float FocusCm)
	{
		if (Env && Env->Post) UpdateDepthOfFieldTo(Env->Post->Settings, Value, bReplay, bInterior, FocusCm);
	}
}
