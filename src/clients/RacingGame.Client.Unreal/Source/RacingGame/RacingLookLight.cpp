#include "RacingGameStrict.h"
#include "RacingLookLight.h"
#include "RacingRender.h"
#include "RacingRenderQuality.h"
#include "RacingEnvironment.h"
#include "Components/PostProcessComponent.h"

namespace RacingRender
{
	bool IsLightSetting(int32 Setting)
	{
		return Setting == RG_HOST_RENDER_SETTING_UNREAL_RAY_RECONSTRUCTION
			|| Setting == RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_LIGHTING
			|| Setting == RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_BOUNCES
			|| Setting == RG_HOST_RENDER_SETTING_UNREAL_TRANSLUCENT_REFLECTIONS;
	}

	void ApplyLightTo(FPostProcessSettings* S, int32 Setting, int32 Value)
	{
		const int32 V = Value < 0 ? LightPreset(Setting) : Value;
		switch (Setting)
		{
		case RG_HOST_RENDER_SETTING_UNREAL_RAY_RECONSTRUCTION:
			// Sonde S1 : r.NGX.DLSS.DenoiserMode = 1 (DLSS-RR) ; sans DLSS actif, 0.
			SetCVarOptional(TEXT("r.NGX.DLSS.DenoiserMode"), (V == 1 && GetCVar(TEXT("r.NGX.DLSS.Enable"), 0.f) > 0.5f) ? 1.f : 0.f);
			break;
		case RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_LIGHTING:
			if (CurrentQuality() == 0)
			{
				UE_LOG(LogRacingRender, Log, TEXT("RG_RENDER UnrealReflectionLighting=%d sans effet a la qualite Bas (reflets d'ecran)"), V);
				break;
			}
			if (V == 2) SetCVarOptional(TEXT("r.Lumen.HardwareRayTracing.HitLighting.Allowed"), 1.f);   // sonde S4
			if (S)
			{
				static const ELumenRayLightingModeOverride Modes[3] = {
					ELumenRayLightingModeOverride::SurfaceCache,
					ELumenRayLightingModeOverride::HitLightingForReflections,
					ELumenRayLightingModeOverride::HitLighting };
				S->bOverride_LumenRayLightingMode = true;
				S->LumenRayLightingMode = Modes[FMath::Clamp(V, 0, 2)];
			}
			break;
		case RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_BOUNCES:
			if (S)
			{
				S->bOverride_LumenMaxReflectionBounces = true;
				S->LumenMaxReflectionBounces = V;
			}
			break;
		case RG_HOST_RENDER_SETTING_UNREAL_TRANSLUCENT_REFLECTIONS:
			SetCVar(TEXT("r.Lumen.TranslucencyReflections.FrontLayer.Enable"), V > 0 ? 1.f : 0.f);
			break;
		default: break;
		}
	}

	void ApplyLight(int32 Setting, int32 Value, ARacingEnvironment* Env)
	{
		ApplyLightTo(Env && Env->Post ? &Env->Post->Settings : nullptr, Setting, Value);
	}
}
