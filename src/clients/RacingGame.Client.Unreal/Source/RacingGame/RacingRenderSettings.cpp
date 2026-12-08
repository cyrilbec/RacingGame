#include "RacingGameStrict.h"
#include "RacingRenderSettings.h"
#include "RacingRender.h"
#include "RacingVegetationLook.h"
#include "RacingGroundLook.h"
#include "RacingTracksideScatter.h"
#include "RacingEnvironment.h"

namespace RacingRender
{
	namespace
	{
		TMap<int32, int32> GSettings;

		bool Has(int32 Value) { return Value >= 0; }
	}

	void SetSetting(int32 SettingId, int32 Value) { GSettings.Add(SettingId, Value); }

	int32 Setting(int32 SettingId)
	{
		const int32* Found = GSettings.Find(SettingId);
		return Found ? *Found : -1;
	}

	int32 Percent(int32 SettingId)
	{
		const int32 Value = Setting(SettingId);
		return Has(Value) ? Value : 100;
	}

	int32 ParticleCollision()
	{
		const int32 Value = Setting(RG_HOST_RENDER_SETTING_PARTICLE_COLLISION);
		return Has(Value) ? Value : 2;
	}

	float ParticleSoftFade()
	{
		const int32 Value = Setting(RG_HOST_RENDER_SETTING_PARTICLE_SOFT_FADE);
		return Has(Value) ? (Value > 0 ? 1.f : 0.f) : 1.f;
	}

	void ApplySettings(ARacingEnvironment* Env)
	{
		struct FApplied { int32 Id; const TCHAR* Name; };
		static const FApplied Applied[] = {
			{ RG_HOST_RENDER_SETTING_RESOLUTION_SCALE, TEXT("RESOLUTION_SCALE") },
			{ RG_HOST_RENDER_SETTING_SHADOW_QUALITY, TEXT("SHADOW_QUALITY") },
			{ RG_HOST_RENDER_SETTING_GLOBAL_ILLUMINATION, TEXT("GLOBAL_ILLUMINATION") },
			{ RG_HOST_RENDER_SETTING_REFLECTION_QUALITY, TEXT("REFLECTION_QUALITY") },
			{ RG_HOST_RENDER_SETTING_VEGETATION_DISTANCE, TEXT("VEGETATION_DISTANCE") },
			{ RG_HOST_RENDER_SETTING_GRASS_DENSITY, TEXT("GRASS_DENSITY") },
			{ RG_HOST_RENDER_SETTING_FRAME_RATE_LIMIT, TEXT("FRAME_RATE_LIMIT") },
			{ RG_HOST_RENDER_SETTING_VERTICAL_SYNC, TEXT("VERTICAL_SYNC") },
			{ RG_HOST_RENDER_SETTING_UNREAL_ANTI_ALIASING, TEXT("UNREAL_ANTI_ALIASING") },
			{ RG_HOST_RENDER_SETTING_UNREAL_DLSS, TEXT("UNREAL_DLSS") },
			{ RG_HOST_RENDER_SETTING_UNREAL_FRAME_GENERATION, TEXT("UNREAL_FRAME_GENERATION") },
			{ RG_HOST_RENDER_SETTING_UNREAL_HARDWARE_RAY_TRACING, TEXT("UNREAL_HARDWARE_RAY_TRACING") },
			{ RG_HOST_RENDER_SETTING_UNREAL_VIRTUAL_SHADOW_MAPS, TEXT("UNREAL_VIRTUAL_SHADOW_MAPS") },
			{ RG_HOST_RENDER_SETTING_UNREAL_TEXTURE_QUALITY, TEXT("UNREAL_TEXTURE_QUALITY") },
			{ RG_HOST_RENDER_SETTING_UNREAL_POST_PROCESS_QUALITY, TEXT("UNREAL_POST_PROCESS_QUALITY") },
			{ RG_HOST_RENDER_SETTING_PARTICLE_COLLISION, TEXT("PARTICLE_COLLISION") },
			{ RG_HOST_RENDER_SETTING_PARTICLE_SOFT_FADE, TEXT("PARTICLE_SOFT_FADE") },
			{ RG_HOST_RENDER_SETTING_GRASS_VARIATION, TEXT("GRASS_VARIATION") },
			{ RG_HOST_RENDER_SETTING_UNREAL_SCANNED_SURFACES, TEXT("UNREAL_SCANNED_SURFACES") },
			{ RG_HOST_RENDER_SETTING_UNREAL_TRACKSIDE_SCATTER, TEXT("UNREAL_TRACKSIDE_SCATTER") },
		};
		FString Journal;
		for (const FApplied& Row : Applied)
		{
			const int32 Id = Row.Id;
			const int32 V = Setting(Id);
			const float F = float(V);
			if (Has(V))
			{
				switch (Id)
				{
				case RG_HOST_RENDER_SETTING_RESOLUTION_SCALE: SetCVar(TEXT("r.ScreenPercentage"), F); break;
				case RG_HOST_RENDER_SETTING_SHADOW_QUALITY: SetCVar(TEXT("sg.ShadowQuality"), F); break;
				case RG_HOST_RENDER_SETTING_GLOBAL_ILLUMINATION: SetCVar(TEXT("sg.GlobalIlluminationQuality"), F); break;
				case RG_HOST_RENDER_SETTING_REFLECTION_QUALITY: SetCVar(TEXT("sg.ReflectionQuality"), F); break;
				case RG_HOST_RENDER_SETTING_VEGETATION_DISTANCE: SetCVar(TEXT("foliage.LODDistanceScale"), F / 100.f); break;
				case RG_HOST_RENDER_SETTING_GRASS_DENSITY: break;   // RacingRender::GrassDensity() : préréglage × Percent / 100
				case RG_HOST_RENDER_SETTING_FRAME_RATE_LIMIT: SetCVar(TEXT("t.MaxFPS"), F); break;
				case RG_HOST_RENDER_SETTING_VERTICAL_SYNC: SetCVar(TEXT("r.VSync"), F); break;
				case RG_HOST_RENDER_SETTING_UNREAL_ANTI_ALIASING: SetCVar(TEXT("r.AntiAliasingMethod"), F); break;
				case RG_HOST_RENDER_SETTING_UNREAL_DLSS: SetCVarOptional(TEXT("r.NGX.DLSS.Enable"), F); break;
				case RG_HOST_RENDER_SETTING_UNREAL_FRAME_GENERATION: break;   // source de FrameGen dans ApplyQuality
				case RG_HOST_RENDER_SETTING_UNREAL_HARDWARE_RAY_TRACING: SetCVar(TEXT("r.Lumen.HardwareRayTracing"), F); break;
				case RG_HOST_RENDER_SETTING_UNREAL_VIRTUAL_SHADOW_MAPS: SetCVar(TEXT("r.Shadow.Virtual.Enable"), F); break;
				case RG_HOST_RENDER_SETTING_UNREAL_TEXTURE_QUALITY: SetCVar(TEXT("sg.TextureQuality"), F); break;
				case RG_HOST_RENDER_SETTING_UNREAL_POST_PROCESS_QUALITY: SetCVar(TEXT("sg.PostProcessQuality"), F); break;
				case RG_HOST_RENDER_SETTING_PARTICLE_COLLISION: break;   // lu par FRacingNiagaraFeed::Init (User.ParticleCollision)
				case RG_HOST_RENDER_SETTING_PARTICLE_SOFT_FADE: break;   // ParticleSoftFade() écrit dans MPC_RgWeather par ARacingEnvironment::Tick
				case RG_HOST_RENDER_SETTING_GRASS_VARIATION: break;   // ApplyGrassVariation après la boucle (Auto compris)
				case RG_HOST_RENDER_SETTING_UNREAL_SCANNED_SURFACES: ApplyGroundLook(Id, V); break;
				case RG_HOST_RENDER_SETTING_UNREAL_TRACKSIDE_SCATTER: break;   // ApplyScatter après la boucle (Auto compris)
				case RG_HOST_RENDER_SETTING_UNREAL_LEAF_TRANSMISSION: break;   // ApplyVegetationLook après la boucle (Auto compris)
				default: break;
				}
			}
			Journal += FString::Printf(TEXT("%s%s=%s"), Journal.IsEmpty() ? TEXT("") : TEXT(" "), Row.Name, Has(V) ? *FString::FromInt(V) : TEXT("auto"));
		}
		ApplyVegetationLook(RG_HOST_RENDER_SETTING_UNREAL_LEAF_TRANSMISSION, Setting(RG_HOST_RENDER_SETTING_UNREAL_LEAF_TRANSMISSION), Env ? Env->GetWorld() : nullptr);
		if (!Has(Setting(RG_HOST_RENDER_SETTING_UNREAL_SCANNED_SURFACES))) ApplyGroundLook(RG_HOST_RENDER_SETTING_UNREAL_SCANNED_SURFACES, RG_RENDER_AUTO);   // Auto : préréglage
		ApplyGrassVariation(Setting(RG_HOST_RENDER_SETTING_GRASS_VARIATION), Env ? Env->GetWorld() : nullptr);
		ApplyScatter(RG_HOST_RENDER_SETTING_UNREAL_TRACKSIDE_SCATTER, Setting(RG_HOST_RENDER_SETTING_UNREAL_TRACKSIDE_SCATTER), Env ? Env->GetWorld() : nullptr);
		UE_LOG(LogRacingRender, Log, TEXT("RG_RENDER_SETTINGS %s"), *Journal);
		(void)Env;
	}
}
