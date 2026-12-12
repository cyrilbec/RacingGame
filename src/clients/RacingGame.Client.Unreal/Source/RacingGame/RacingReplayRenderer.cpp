#include "RacingGameStrict.h"
#include "RacingReplayRenderer.h"
#include "RacingCarPawn.h"
#include "RacingEnvironment.h"
#include "RacingHostSubsystem.h"
#include "RacingRender.h"
#include "RacingRenderQuality.h"
#include "Dom/JsonObject.h"
#include "Serialization/JsonReader.h"
#include "Serialization/JsonSerializer.h"
#include "Engine/Engine.h"
#include "Engine/GameInstance.h"
#include "Engine/GameViewportClient.h"
#include "Engine/World.h"
#include "GameFramework/GameUserSettings.h"
#include "GameFramework/WorldSettings.h"
#include "GenericPlatform/GenericPlatformMisc.h"
#include "HAL/FileManager.h"
#include "HAL/PlatformTime.h"
#include "Kismet/GameplayStatics.h"
#include "Misc/App.h"
#include "Misc/CommandLine.h"
#include "Misc/FileHelper.h"
#include "Misc/Parse.h"
#include "Misc/Paths.h"
#include "UnrealClient.h"

namespace
{
	// Images moteur sans avancer l'hôte avant le rejeu : vue intérieure atteinte, exposition et ressources établies.
	constexpr int32 SettleFrames = 240;
	// Mode cinéma : images d'accumulation après l'avance (contrat-rejeu.md, « Tâche de rendu »).
	constexpr int32 CinemaFrames = 8;
	// Path tracer : images au-delà du nombre d'échantillons (un échantillon par image), pour le débruitage de la dernière.
	constexpr int32 PathTracerMarginFrames = 4;
	constexpr int32 MaxWaitHostFrames = 3000, MaxWaitFileFrames = 600;

	struct FSetting
	{
		const TCHAR* Name;
		float Value;
	};

	// Mode cinéma : Lumen et ombres au-delà du préréglage Ultra. Liste consignée dans le README du client.
	const FSetting CinemaSettings[] = {
		{ TEXT("r.Lumen.ScreenProbeGather.DownsampleFactor"), 8.f },
		{ TEXT("r.Lumen.ScreenProbeGather.TracingOctahedronResolution"), 16.f },
		{ TEXT("r.Lumen.ScreenProbeGather.RadianceCache.ProbeResolution"), 64.f },
		{ TEXT("r.Lumen.ScreenProbeGather.RadianceCache.NumProbesToTraceBudget"), 1000.f },
		{ TEXT("r.LumenScene.Radiosity.ProbeSpacing"), 2.f },
		{ TEXT("r.LumenScene.Radiosity.HemisphereProbeResolution"), 8.f },
		{ TEXT("r.LumenScene.DirectLighting.UpdateFactor"), 4.f },
		{ TEXT("r.LumenScene.Radiosity.UpdateFactor"), 8.f },
		{ TEXT("r.Shadow.Virtual.SMRT.RayCountDirectional"), 16.f },
		{ TEXT("r.Shadow.Virtual.SMRT.RayCountLocal"), 16.f },
		{ TEXT("r.Shadow.Virtual.MaxPhysicalPages"), 8192.f },
		{ TEXT("r.ScreenPercentage"), 100.f },
	};
}

namespace RacingReplayRender
{
	bool IsRequested(FString* Path)
	{
		FString Value;
		const bool bFound = FParse::Value(FCommandLine::Get(), TEXT("-rgreplayrender="), Value) && !Value.IsEmpty();
		if (bFound && Path) *Path = Value;
		return bFound;
	}
}

ARacingReplayRenderer::ARacingReplayRenderer()
{
	PrimaryActorTick.bCanEverTick = true;
	PrimaryActorTick.TickGroup = TG_PostUpdateWork;   // après la voiture : l'avance demandée vaut pour l'image moteur suivante
}

bool ARacingReplayRenderer::LoadTask(const FString& Path)
{
	FString Text, Mode;
	TSharedPtr<FJsonObject> Root;
	if (!FFileHelper::LoadFileToString(Text, *Path) || !FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Text), Root) || !Root.IsValid())
	{
		UE_LOG(LogRacingRender, Error, TEXT("RG_REPLAYRENDER tache illisible : %s"), *Path);
		return false;
	}
	Root->TryGetStringField(TEXT("outDir"), OutDir);
	Root->TryGetStringField(TEXT("mode"), Mode);
	double N = 0;
	if (Root->TryGetNumberField(TEXT("fps"), N)) Fps = static_cast<int32>(N);
	if (Root->TryGetNumberField(TEXT("width"), N)) Width = static_cast<int32>(N);
	if (Root->TryGetNumberField(TEXT("height"), N)) Height = static_cast<int32>(N);
	if (Root->TryGetNumberField(TEXT("samples"), N)) Samples = static_cast<int32>(N);
	if (Root->TryGetNumberField(TEXT("start"), N)) StartSeconds = N;
	if (Root->TryGetNumberField(TEXT("duration"), N)) DurationSeconds = N;
	const TArray<TSharedPtr<FJsonValue>>* List = nullptr;
	if (Root->TryGetArrayField(TEXT("cameras"), List))
	{
		for (const TSharedPtr<FJsonValue>& V : *List)
		{
			const TSharedPtr<FJsonObject> O = V->AsObject();
			double From = 0.0;
			FString Name;
			if (!O.IsValid() || !O->TryGetNumberField(TEXT("from"), From) || !O->TryGetStringField(TEXT("camera"), Name)
				|| !(Name == TEXT("tv") || Name == TEXT("chase") || Name == TEXT("onboard")))
			{
				UE_LOG(LogRacingRender, Error, TEXT("RG_REPLAYRENDER plan de camera invalide : %s"), *Path);
				return false;
			}
			++IgnoredCameraCuts;
		}
		if (IgnoredCameraCuts > 0)
			UE_LOG(LogRacingRender, Warning, TEXT("RG_REPLAYRENDER plan de %d coupes ignore : l'hote tient les cameras de rejeu (alternance TV, poursuite, embarquee)"), IgnoredCameraCuts);
	}
	FrameCount = FMath::RoundToInt(DurationSeconds * Fps);
	bPathTracer = Mode == TEXT("pathtracer");
	if (OutDir.IsEmpty() || !(bPathTracer || Mode == TEXT("cinema")) || Fps <= 0 || Width <= 0 || Height <= 0 || Samples <= 0 || StartSeconds < 0.0 || FrameCount <= 0)
	{
		UE_LOG(LogRacingRender, Error, TEXT("RG_REPLAYRENDER tache incomplete (outDir, mode cinema|pathtracer, fps, width, height, samples, start, duration) : %s"), *Path);
		return false;
	}
	IFileManager::Get().MakeDirectory(*OutDir, true);

	// Pas fixe du moteur dès le chargement : chaque image vaut 1/fps, quel que soit son temps de calcul.
	FApp::SetFixedDeltaTime(1.0 / Fps);
	FApp::SetUseFixedTimeStep(true);
	bTaskOk = true;
	return true;
}

bool ARacingReplayRenderer::Setup()
{
	// Ni HUD (ARacingHud) ni messages du moteur à l'écran (« [VSM] ... overflow »).
	if (GEngine) GEngine->Exec(GetWorld(), TEXT("DisableAllScreenMessages"));
	RacingRender::SetCVar(TEXT("t.MaxFPS"), 0.f);
	RacingRender::SetCVar(TEXT("r.VSync"), 0.f);
	if (UGameUserSettings* Settings = GEngine ? GEngine->GetGameUserSettings() : nullptr)
	{
		Settings->SetOverallScalabilityLevel(3);
		Settings->ApplySettings(false);
	}
	RacingRender::ApplyQuality(3, Env);
	// Fenêtre agrandie par l'échelle DPI du système : taille forcée en pixels.
	FVector2D Size = FVector2D::ZeroVector;
	if (GEngine && GEngine->GameViewport) GEngine->GameViewport->GetViewportSize(Size);
	if (GEngine && (FMath::RoundToInt(Size.X) != Width || FMath::RoundToInt(Size.Y) != Height))
		GEngine->Exec(GetWorld(), *FString::Printf(TEXT("r.SetRes %dx%dw"), Width, Height));

	if (!bPathTracer)
	{
		for (const FSetting& Setting : CinemaSettings)
		{
			const float Before = RacingRender::GetCVar(Setting.Name, -1.f);
			if (!RacingRender::SetCVar(Setting.Name, Setting.Value)) return false;
			UE_LOG(LogRacingRender, Log, TEXT("RG_REPLAYRENDER cvar %s %g -> %g"), Setting.Name, Before, RacingRender::GetCVar(Setting.Name, -1.f));
		}
		return true;
	}
	if (RacingRender::GetCVar(TEXT("r.PathTracing"), 0.f) < 1.f)
	{
		UE_LOG(LogRacingRender, Error, TEXT("RG_REPLAYRENDER path tracer indisponible : r.PathTracing=0 (DefaultEngine.ini)"));
		return false;
	}
	if (!RacingRender::SetCVar(TEXT("r.ScreenPercentage"), 100.f) || !RacingRender::SetCVar(TEXT("r.PathTracing.SamplesPerPixel"), static_cast<float>(Samples))
		|| !RacingRender::SetCVar(TEXT("r.PathTracing.Denoiser"), 1.f) || !RacingRender::SetCVar(TEXT("r.PathTracing.ProgressDisplay"), 0.f)) return false;
	// Pas de suréchantillonnage temporel sur l'image accumulée.
	RacingRender::SetCVarOptional(TEXT("r.NGX.DLSS.Enable"), 0.f);
	UGameViewportClient* Viewport = GEngine ? GEngine->GameViewport : nullptr;
	if (Viewport) Viewport->ConsoleCommand(TEXT("viewmode pathtracing"));   // commande propre au viewport : GEngine->Exec ne l'atteint pas
	if (!Viewport || !Viewport->EngineShowFlags.PathTracing)
	{
		UE_LOG(LogRacingRender, Error, TEXT("RG_REPLAYRENDER vue path tracing refusee par le viewport"));
		return false;
	}
	return true;
}

URacingHostSubsystem* ARacingReplayRenderer::GetHostSubsystem() const
{
	const UGameInstance* Instance = GetWorld() ? GetWorld()->GetGameInstance() : nullptr;
	return Instance ? Instance->GetSubsystem<URacingHostSubsystem>() : nullptr;
}

ARacingCarPawn* ARacingReplayRenderer::FindPawn() const
{
	return Cast<ARacingCarPawn>(UGameplayStatics::GetPlayerPawn(this, 0));
}

FString ARacingReplayRenderer::FramePath(int32 Index) const
{
	return FPaths::Combine(OutDir, FString::Printf(TEXT("frame_%06d.png"), Index));
}

void ARacingReplayRenderer::RequestStep(ARacingCarPawn& Pawn, float Seconds)
{
	if (AWorldSettings* Settings = GetWorld()->GetWorldSettings()) Settings->SetTimeDilation(1.f);
	InvalidateOnMaterials(true);
	Pawn.RequestHostStep(Seconds);
}

void ARacingReplayRenderer::InvalidateOnMaterials(bool bInvalidate)
{
	if (bPathTracer) RacingRender::SetCVar(TEXT("r.PathTracing.InvalidateOnMaterialParameterChange"), bInvalidate ? 1.f : 0.f);
}

void ARacingReplayRenderer::FreezeWorld()
{
	// Dilatation minimale et non pause : une vue en pause ne met plus à jour son historique temporel.
	if (AWorldSettings* Settings = GetWorld()->GetWorldSettings()) Settings->SetTimeDilation(Settings->MinGlobalTimeDilation);
}

void ARacingReplayRenderer::Fail(const FString& Why)
{
	UE_LOG(LogRacingRender, Error, TEXT("RG_REPLAYRENDER echec image=%d %s"), Frame, *Why);
	++Failures;
	Finish();
}

void ARacingReplayRenderer::Finish()
{
	UE_LOG(LogRacingRender, Log, TEXT("RG_REPLAYRENDER fin mode=%s images=%d/%d echecs=%d duree_s=%.1f"), bPathTracer ? TEXT("pathtracer") : TEXT("cinema"),
		Frame, FrameCount, Failures, BeginWall > 0.0 ? FPlatformTime::Seconds() - BeginWall : 0.0);
	Stage = EStage::Done;
	FPlatformMisc::RequestExitWithStatus(false, Failures > 0 ? 1 : 0);
}

void ARacingReplayRenderer::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	if (!bTaskOk || Stage == EStage::Done) return;

	URacingHostSubsystem* Host = GetHostSubsystem();
	ARacingCarPawn* Pawn = FindPawn();
	const rg_frame_view* View = Host ? Host->GetLastView() : nullptr;
	const float Step = 1.f / Fps;

	if (Stage == EStage::WaitHost)
	{
		if (Host && Host->IsStarted() && Pawn && Pawn->IsBuilt() && Pawn->GetReplayCameras())
		{
			if (!Setup()) { Fail(TEXT("reglages de rendu")); return; }
			Counter = 0;
			Stage = EStage::Settle;
			RequestStep(*Pawn, 0.f);
		}
		else if (++Counter > MaxWaitHostFrames) Fail(TEXT("hote ou voiture absents"));
		return;
	}
	if (!Host || !Pawn) { Fail(TEXT("hote ou voiture absents")); return; }

	switch (Stage)
	{
	case EStage::Settle:
		if (++Counter < SettleFrames) { RequestStep(*Pawn, 0.f); break; }
		if (!View || View->replay.active == 0) { Fail(TEXT("aucun rejeu actif (session sans replayPath ?)")); break; }
		UE_LOG(LogRacingRender, Log, TEXT("RG_REPLAYRENDER debut mode=%s images=%d fps=%d taille=%dx%d echantillons=%d depart=%.3f s vue_hote=%d"),
			bPathTracer ? TEXT("pathtracer") : TEXT("cinema"), FrameCount, Fps, Width, Height, bPathTracer ? Samples : CinemaFrames, StartSeconds, View->camera.view_index);
		BeginWall = FPlatformTime::Seconds();
		Stage = EStage::PreRoll;
		break;
	case EStage::PreRoll:
		// Avance jusqu'au départ, un pas de sortie par image moteur (traces et particules vivent comme pendant le rendu).
		if (View && View->replay.simulation_seconds < StartSeconds - 0.5 * Step)
		{
			if (View->replay.ended) { Fail(TEXT("rejeu termine avant le depart demande")); break; }
			RequestStep(*Pawn, Step);
		}
		else Stage = EStage::Advance;
		break;
	case EStage::Advance:
		if (Frame >= FrameCount) { Finish(); break; }
		FrameWall = FPlatformTime::Seconds();
		RequestStep(*Pawn, Step);
		Counter = -1;
		Stage = EStage::Accumulate;
		break;
	case EStage::Accumulate:
	{
		// Premier passage : l'image moteur qui vient d'avancer l'hôte ; le monde est figé à partir de la suivante.
		if (++Counter == 0)
		{
			FreezeWorld();
			if (!View) { Fail(TEXT("hote sans image")); break; }
			const rg_vec3& P = View->body.position;
			const rg_quat& Q = View->body.rotation;
			UE_LOG(LogRacingRender, Log, TEXT("RG_REPLAY pose image=%d pas=%lld t=%.9f position=(%.9g, %.9g, %.9g) rotation=(%.9g, %.9g, %.9g, %.9g) fini=%d"), Frame,
				static_cast<long long>(View->replay.latest_tick), static_cast<double>(View->replay.simulation_seconds), P.x, P.y, P.z, Q.x, Q.y, Q.z, Q.w,
				static_cast<int32>(View->replay.ended));
		}
		// Scène figée : les paramètres de matériaux réécrits à chaque image (météo, particules) ne relancent plus l'accumulation.
		if (Counter == 1) InvalidateOnMaterials(false);
		if (Counter < (bPathTracer ? Samples + PathTracerMarginFrames : CinemaFrames)) break;
		const FString Path = FramePath(Frame);
		IFileManager::Get().Delete(*Path, false, true, true);
		FScreenshotRequest::RequestScreenshot(Path, false, false);
		Counter = 0;
		Stage = EStage::WaitFile;
		break;
	}
	case EStage::WaitFile:
	{
		const FString Path = FramePath(Frame);
		if (!FScreenshotRequest::IsScreenshotRequested() && IFileManager::Get().FileSize(*Path) > 0)
		{
			FVector2D Size = FVector2D::ZeroVector;
			if (GEngine && GEngine->GameViewport) GEngine->GameViewport->GetViewportSize(Size);
			if (FMath::RoundToInt(Size.X) != Width || FMath::RoundToInt(Size.Y) != Height)
			{
				Fail(FString::Printf(TEXT("taille du viewport %dx%d au lieu de %dx%d"), static_cast<int32>(FMath::RoundToInt(Size.X)), static_cast<int32>(FMath::RoundToInt(Size.Y)), Width, Height));
				break;
			}
			const double Now = FPlatformTime::Seconds();
			UE_LOG(LogRacingRender, Log, TEXT("RG_REPLAYRENDER image=%d ok rendu_s=%.2f reste_s=%.0f"), Frame, Now - FrameWall, (Now - FrameWall) * (FrameCount - Frame - 1));
			++Frame;
			Stage = EStage::Advance;
		}
		else if (++Counter > MaxWaitFileFrames) Fail(TEXT("PNG non ecrit"));
		break;
	}
	case EStage::WaitHost: case EStage::Done: break;
	default: break;
	}
}
