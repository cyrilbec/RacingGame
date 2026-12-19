#include "RacingGameStrict.h"
#include "RacingPerf.h"
#include "RacingRenderSettings.h"
#include "RacingEnvironment.h"
#include "RacingCapture.h"
#include "RacingReplayRenderer.h"
#include "RacingRender.h"
#include "rg_host.h"
#include "DynamicResolutionState.h"
#include "Engine/Engine.h"
#include "GameFramework/GameUserSettings.h"
#include "HAL/IConsoleManager.h"
#include "HAL/PlatformTime.h"
#include "UObject/Class.h"
#include "UObject/UnrealType.h"
#include "UObject/UObjectGlobals.h"
#include "UObject/UObjectArray.h"
#include <atomic>
#include "Components/PostProcessComponent.h"
#include "RHI.h"
#include "RacingHostSubsystem.h"
#include "Misc/CommandLine.h"
#include "Misc/Parse.h"

namespace
{
	/** Qualité et cible du préréglage, mémorisées par Apply pour le journal. */
	int32 GPerfQuality = 0;
	int32 GPerfTargetFps = 0;
	/** Valeur Reflex réellement appliquée (après forçage par la génération d'images). */
	int32 GPerfReflex = 0;
	/** Sortie HDR accordée par l'écran au dernier Apply. */
	bool bGPerfHdr = false;
	/** Fenêtre de mesure en cours. */
	TArray<float> GFrameMs;
	double GWindowSeconds = 0.0;
	double GGpuMsSum = 0.0;
	double GCpuGameSum = 0.0, GCpuRenderSum = 0.0, GCpuRhiSum = 0.0;

	/**
	 * Objets Unreal créés pendant la conduite : le décompte part de la fin de la chauffe (WarmupWindows fenêtres de 5 s, comme les
	 * fenêtres ignorées par tools/unreal/perf-unreal.ps1) ; un objet créé puis ramassé est compté (le nombre d'objets vivants ne le montre pas).
	 */
	constexpr int32 WarmupWindows = 2;
	class FCreationCounter final : public FUObjectArray::FUObjectCreateListener
	{
	public:
		virtual void NotifyUObjectCreated(const UObjectBase*, int32) override { Created.fetch_add(1, std::memory_order_relaxed); }
		virtual void OnUObjectArrayShutdown() override { GUObjectArray.RemoveUObjectCreateListener(this); }
		std::atomic<int64> Created{ 0 };
	};
	FCreationCounter* GCreations = nullptr;
	int64 GCreatedAtWarmupEnd = 0;
	int32 GWindows = 0;

	/**
	 * Latence Reflex (ms) lue par la bibliothèque Blueprint de Streamline (UStreamlineLibraryReflex, greffon facultatif),
	 * appelée par réflexion Unreal : aucune dépendance de module. Elle ne lit que le module de latence appartenant à
	 * Streamline (pointeur comparé à son singleton avant tout appel), jamais une entrée inconnue de IModularFeatures,
	 * dont la liste a renvoyé des pointeurs invalides (lecture à 0xffffffffffffffff). 0 : greffon absent ou mesure nulle.
	 */
	float StreamlineLatencyMs(const TCHAR* Function)
	{
		const UClass* Library = FindObject<UClass>(nullptr, TEXT("/Script/StreamlineReflexBlueprint.StreamlineLibraryReflex"));
		UFunction* Fn = Library ? Library->FindFunctionByName(Function) : nullptr;
		const FFloatProperty* Ret = Fn ? CastField<FFloatProperty>(Fn->GetReturnProperty()) : nullptr;
		if (!Ret || Fn->NumParms != 1 || !Fn->HasAnyFunctionFlags(FUNC_Static)) return 0.f;
		TArray<uint8, TInlineAllocator<16>> Parms;
		Parms.SetNumZeroed(FMath::Max<int32>(Fn->ParmsSize, 1));
		Library->GetDefaultObject()->ProcessEvent(Fn, Parms.GetData());
		return Ret->GetPropertyValue_InContainer(Parms.GetData());
	}

	float ScreenPercent()
	{
		if (GEngine)
		{
			FDynamicResolutionStateInfos Infos;
			GEngine->GetDynamicResolutionCurrentStateInfos(Infos);
			if (Infos.Status == EDynamicResolutionStatus::Enabled)
				return Infos.ResolutionFractionApproximations[GDynamicPrimaryResolutionFraction] * 100.f;
		}
		const IConsoleVariable* Var = IConsoleManager::Get().FindConsoleVariable(TEXT("r.ScreenPercentage"));
		return Var ? Var->GetFloat() : 0.f;
	}
}

namespace RacingPerf
{
	int32 Reflex()
	{
		const int32 V = RacingRender::Setting(RG_HOST_RENDER_SETTING_UNREAL_REFLEX);
		return V < 0 ? 1 : V;
	}

	int32 DynamicTargetFps(int32 PresetTargetFps)
	{
		const int32 V = RacingRender::Setting(RG_HOST_RENDER_SETTING_UNREAL_DYNAMIC_RESOLUTION);
		return V < 0 ? PresetTargetFps : V;
	}

	int32 MegaLights(int32 Quality)
	{
		const int32 V = RacingRender::Setting(RG_HOST_RENDER_SETTING_UNREAL_MEGA_LIGHTS);
		return V < 0 ? (Quality >= 2 ? 1 : 0) : V;
	}

	int32 HdrNits()
	{
		const int32 V = RacingRender::Setting(RG_HOST_RENDER_SETTING_UNREAL_HDR);
		return V < 0 ? 0 : V;
	}

	bool IsOffline()
	{
		return RacingCapture::IsRequested() || RacingReplayRender::IsRequested();
	}

	void Apply(int32 Quality, int32 PresetTargetFps, ARacingEnvironment* Env)
	{
		GPerfQuality = Quality;
		GPerfTargetFps = PresetTargetFps;

		// Reflex : coupé hors ligne ; la génération d'images (DLSSG) l'exige au moins au niveau 1.
		int32 R = IsOffline() ? 0 : Reflex();
		if (RacingRender::GetCVar(TEXT("r.Streamline.DLSSG.Enable"), 0.f) == 1.f) R = FMath::Max(R, 1);
		RacingRender::SetCVarOptional(TEXT("t.Streamline.Reflex.Enable"), R > 0 ? 1.f : 0.f);
		RacingRender::SetCVarOptional(TEXT("t.Streamline.Reflex.Mode"), static_cast<float>(R));
		GPerfReflex = R;

		// Résolution dynamique : coupée hors ligne ; r.ScreenPercentage (préréglage ou « Échelle de rendu ») est le plafond.
		// Mode 2 : active quel que soit UGameUserSettings.
		const int32 T = IsOffline() ? 0 : DynamicTargetFps(PresetTargetFps);
		if (T > 0)
		{
			const float Max = RacingRender::GetCVar(TEXT("r.ScreenPercentage"), 100.f);
			RacingRender::SetCVar(TEXT("r.DynamicRes.FrameTimeBudget"), 1000.f / static_cast<float>(T));
			RacingRender::SetCVar(TEXT("r.DynamicRes.MaxScreenPercentage"), Max);
			RacingRender::SetCVar(TEXT("r.DynamicRes.MinScreenPercentage"), FMath::Min(50.f, Max));
		}
		RacingRender::SetCVar(TEXT("r.DynamicRes.OperationMode"), T > 0 ? 2.f : 0.f);

		// MegaLights : réglage du post-process ; les lumières elles-mêmes ne changent pas.
		if (Env && Env->Post)
		{
			Env->Post->Settings.bOverride_bMegaLights = true;
			Env->Post->Settings.bMegaLights = MegaLights(Quality) == 1;
		}

		// Sortie HDR : coupée hors ligne et sans écran HDR.
		const int32 N = IsOffline() ? 0 : HdrNits();
		UGameUserSettings* U = GEngine ? GEngine->GetGameUserSettings() : nullptr;
		bGPerfHdr = U && N > 0 && U->SupportsHDRDisplayOutput();
		if (U) U->EnableHDRDisplayOutput(bGPerfHdr, bGPerfHdr ? N : 1000);
		if (N > 0 && !bGPerfHdr) UE_LOG(LogRacingRender, Warning, TEXT("RG_RENDER sortie HDR %d nits demandee sans ecran HDR : image SDR"), N);
		if (bGPerfHdr)
		{
			// HUD composé à part de la scène.
			RacingRender::SetCVar(TEXT("r.HDR.UI.CompositeMode"), 1.f);
			RacingRender::SetCVar(TEXT("r.HDR.UI.Level"), 1.f);
			// Les LUT d'étalonnage sont faites en SDR ; ApplyGrade (avant Apply) les rétablit hors HDR.
			if (Env && Env->Post)
			{
				Env->Post->Settings.bOverride_ColorGradingIntensity = true;
				Env->Post->Settings.ColorGradingIntensity = 0.f;
			}
		}
	}

	void ForceCockpit(const URacingHostSubsystem* Host, const rg_frame_view& View)
	{
		static const bool bWanted = [] { int32 V = 0; FParse::Value(FCommandLine::Get(), TEXT("-rgcockpit="), V); return V != 0; }();
		static int32 Frames = 0, Tries = 0;
		if (!bWanted || !Host || Tries > 8) return;
		if (View.camera.view_index == 2 && View.camera.free_active == 0) { Tries = 9; UE_LOG(LogRacingRender, Log, TEXT("RG_PERF vue interieure atteinte")); return; }
		if (++Frames % 15 == 0 && ++Tries <= 8) const_cast<URacingHostSubsystem*>(Host)->SendAction(1);
	}

	void Sample(float DeltaSeconds)
	{
		if (IsOffline()) return;
		GFrameMs.Add(DeltaSeconds * 1000.f);
		GWindowSeconds += DeltaSeconds;
		GGpuMsSum += FPlatformTime::ToMilliseconds(RHIGetGPUFrameCycles());
		GCpuGameSum += FPlatformTime::ToMilliseconds(GGameThreadTime);
		GCpuRenderSum += FPlatformTime::ToMilliseconds(GRenderThreadTime);
		GCpuRhiSum += FPlatformTime::ToMilliseconds(GRHIThreadTime);
		if (!GCreations)
		{
			GCreations = new FCreationCounter;
			GUObjectArray.AddUObjectCreateListener(GCreations);
		}
		if (GWindowSeconds < 5.0) return;
		if (++GWindows == WarmupWindows) GCreatedAtWarmupEnd = GCreations->Created.load(std::memory_order_relaxed);
		// -1 pendant la chauffe ; ensuite, objets créés depuis la fin de la chauffe.
		const int64 CreatedInRace = GWindows >= WarmupWindows ? GCreations->Created.load(std::memory_order_relaxed) - GCreatedAtWarmupEnd : -1;

		const int32 Count = GFrameMs.Num();
		GFrameMs.Sort();
		const float P99 = GFrameMs[FMath::Clamp(FMath::CeilToInt(0.99 * Count) - 1, 0, Count - 1)];

		// Latence Reflex (Streamline) ; n/d sans greffon, sans Reflex ou avant le premier rapport du pilote.
		FString Latency = TEXT("latence_ms=n/d jeu_ms=n/d rendu_ms=n/d");
		const float Total = StreamlineLatencyMs(TEXT("GetGameToRenderLatencyInMs"));
		if (Total > 0.f)
			Latency = FString::Printf(TEXT("latence_ms=%.2f jeu_ms=%.2f rendu_ms=%.2f"), Total,
				StreamlineLatencyMs(TEXT("GetGameLatencyInMs")), StreamlineLatencyMs(TEXT("GetRenderLatencyInMs")));

		const UGameUserSettings* User = bGPerfHdr && GEngine ? GEngine->GetGameUserSettings() : nullptr;
		UE_LOG(LogRacingRender, Log, TEXT("RG_PERF images=%d image_ms=%.3f p99_ms=%.3f gpu_ms=%.3f ecran_pct=%.1f cpu_jeu_ms=%.3f cpu_rendu_ms=%.3f cpu_rhi_ms=%.3f %s reflex=%d dynres=%d megalights=%d hdr=%d uobjets=%d crees_en_course=%lld"),
			Count, GWindowSeconds * 1000.0 / Count, P99, GGpuMsSum / Count, ScreenPercent(),
			GCpuGameSum / Count, GCpuRenderSum / Count, GCpuRhiSum / Count, *Latency,
			GPerfReflex, DynamicTargetFps(GPerfTargetFps), MegaLights(GPerfQuality), User ? User->GetCurrentHDRDisplayNits() : 0,
			GUObjectArray.GetObjectArrayNumMinusAvailable(), static_cast<long long>(CreatedInRace));

		GFrameMs.Reset();
		GWindowSeconds = 0.0;
		GGpuMsSum = 0.0;
		GCpuGameSum = GCpuRenderSum = GCpuRhiSum = 0.0;
	}
}
