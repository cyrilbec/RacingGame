#include "RacingGameStrict.h"
#include "RacingRenderSettings.h"
#include "RacingRender.h"
#include "RacingLookGrade.h"
#include "RacingLookLight.h"
#include "RacingLookOptics.h"
#include "RacingVolumetricSmoke.h"
#include "RacingEnvironment.h"
#include "Components/PostProcessComponent.h"
#include "RacingVegetationLook.h"
#include "RacingGroundLook.h"
#include "RacingTracksideScatter.h"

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
			{ RG_HOST_RENDER_SETTING_COLOR_LUT, TEXT("COLOR_LUT") },
			{ RG_HOST_RENDER_SETTING_EXHAUST_HAZE, TEXT("EXHAUST_HAZE") },
			{ RG_HOST_RENDER_SETTING_UNREAL_RAY_RECONSTRUCTION, TEXT("UNREAL_RAY_RECONSTRUCTION") },
			{ RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_LIGHTING, TEXT("UNREAL_REFLECTION_LIGHTING") },
			{ RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_BOUNCES, TEXT("UNREAL_REFLECTION_BOUNCES") },
			{ RG_HOST_RENDER_SETTING_UNREAL_TRANSLUCENT_REFLECTIONS, TEXT("UNREAL_TRANSLUCENT_REFLECTIONS") },
			{ RG_HOST_RENDER_SETTING_LENS_EFFECTS, TEXT("LENS_EFFECTS") },
			{ RG_HOST_RENDER_SETTING_UNREAL_BLOOM_METHOD, TEXT("UNREAL_BLOOM_METHOD") },
			{ RG_HOST_RENDER_SETTING_DEPTH_OF_FIELD, TEXT("DEPTH_OF_FIELD") },
			{ RG_HOST_RENDER_SETTING_VOLUMETRIC_FOG_QUALITY, TEXT("VOLUMETRIC_FOG_QUALITY") },
			{ RG_HOST_RENDER_SETTING_LIGHT_SHAFTS, TEXT("LIGHT_SHAFTS") },
			{ RG_HOST_RENDER_SETTING_UNREAL_VOLUMETRIC_PARTICLES, TEXT("UNREAL_VOLUMETRIC_PARTICLES") },
			{ RG_HOST_RENDER_SETTING_GRASS_VARIATION, TEXT("GRASS_VARIATION") },
				{ RG_HOST_RENDER_SETTING_PERF_OVERLAY, TEXT("PERF_OVERLAY") },
			{ RG_HOST_RENDER_SETTING_UNREAL_SCANNED_SURFACES, TEXT("UNREAL_SCANNED_SURFACES") },
			{ RG_HOST_RENDER_SETTING_UNREAL_TRACKSIDE_SCATTER, TEXT("UNREAL_TRACKSIDE_SCATTER") },
			{ RG_HOST_RENDER_SETTING_WALL_FOOT, TEXT("WALL_FOOT") },
			{ RG_HOST_RENDER_SETTING_UNREAL_REFLEX, TEXT("UNREAL_REFLEX") },
			{ RG_HOST_RENDER_SETTING_UNREAL_DYNAMIC_RESOLUTION, TEXT("UNREAL_DYNAMIC_RESOLUTION") },
			{ RG_HOST_RENDER_SETTING_UNREAL_MEGA_LIGHTS, TEXT("UNREAL_MEGA_LIGHTS") },
			{ RG_HOST_RENDER_SETTING_UNREAL_HDR, TEXT("UNREAL_HDR") },
			{ RG_HOST_RENDER_SETTING_SKY_REALTIME, TEXT("SKY_REALTIME") },
		};
		FString Journal;
		for (const FApplied& Row : Applied)
		{
			const int32 Id = Row.Id;
			const int32 V = Setting(Id);
			const float F = float(V);
			if (Has(V) || Id == RG_HOST_RENDER_SETTING_COLOR_LUT || Id == RG_HOST_RENDER_SETTING_UNREAL_VOLUMETRIC_PARTICLES || IsLightSetting(Id) || IsOpticsSetting(Id))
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
				case RG_HOST_RENDER_SETTING_EXHAUST_HAZE: break;   // lu à la construction de la voiture (URacingExhaustHaze::EffectiveSetting)
				case RG_HOST_RENDER_SETTING_COLOR_LUT: if (Env && Env->Post) RacingLook::ApplyGrade(Env->Post->Settings, V); break;   // Auto : Diffusion
				case RG_HOST_RENDER_SETTING_UNREAL_RAY_RECONSTRUCTION:
				case RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_LIGHTING:
				case RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_BOUNCES:
				case RG_HOST_RENDER_SETTING_UNREAL_TRANSLUCENT_REFLECTIONS: ApplyLight(Id, V, Env); break;   // Auto : préréglage (LightPreset)
				case RG_HOST_RENDER_SETTING_LENS_EFFECTS:
				case RG_HOST_RENDER_SETTING_UNREAL_BLOOM_METHOD:
				case RG_HOST_RENDER_SETTING_VOLUMETRIC_FOG_QUALITY:
				case RG_HOST_RENDER_SETTING_LIGHT_SHAFTS: ApplyOptics(Id, V, Env); break;   // Auto : préréglage (OpticsPreset)
				case RG_HOST_RENDER_SETTING_DEPTH_OF_FIELD: break;   // réévalué à chaque image par ARacingCarPawn::Present (UpdateDepthOfField)
				case RG_HOST_RENDER_SETTING_UNREAL_VOLUMETRIC_PARTICLES: ApplyVolumetricSmoke(V); break;   // Auto : 0, 0, 1, 1 ; paramètres de NS_RgParticles posés par FRacingNiagaraFeed::Init
				case RG_HOST_RENDER_SETTING_GRASS_VARIATION: break;   // ApplyGrassVariation après la boucle (Auto compris)
				case RG_HOST_RENDER_SETTING_PERF_OVERLAY: break;   // lu par ARacingHud::DrawHUD
				case RG_HOST_RENDER_SETTING_UNREAL_SCANNED_SURFACES: ApplyGroundLook(Id, V); break;
				case RG_HOST_RENDER_SETTING_UNREAL_TRACKSIDE_SCATTER: break;   // ApplyScatter après la boucle (Auto compris)
				case RG_HOST_RENDER_SETTING_UNREAL_LEAF_TRANSMISSION: break;   // ApplyVegetationLook après la boucle (Auto compris)
				case RG_HOST_RENDER_SETTING_WALL_FOOT: break;   // lu à la pose des rubans (ARacingRibbons::AddRibbonRows, types 6 et 7)
				case RG_HOST_RENDER_SETTING_UNREAL_REFLEX: break;   // RacingPerf::Apply
				case RG_HOST_RENDER_SETTING_UNREAL_DYNAMIC_RESOLUTION: break;   // RacingPerf::Apply
				case RG_HOST_RENDER_SETTING_UNREAL_MEGA_LIGHTS: break;   // RacingPerf::Apply
				case RG_HOST_RENDER_SETTING_UNREAL_HDR: break;   // RacingPerf::Apply
				case RG_HOST_RENDER_SETTING_SKY_REALTIME: break;   // lu à chaque image par ARacingEnvironment::Tick (Auto = actif)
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
