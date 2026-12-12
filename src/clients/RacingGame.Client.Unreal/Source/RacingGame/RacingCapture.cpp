#include "RacingGameStrict.h"
#include "RacingCapture.h"
#include "RacingSpray.h"
#include "RacingTireEmissions.h"
#include "RacingCarPawn.h"
#include "RacingOpponentPawn.h"
#include "RacingEnvironment.h"
#include "RacingHostSubsystem.h"
#include "RacingRender.h"
#include "RacingRenderQuality.h"
#include "RacingRenderSettings.h"
#include "Dom/JsonObject.h"
#include "Serialization/JsonReader.h"
#include "Serialization/JsonSerializer.h"
#include "Engine/Engine.h"
#include "Engine/GameInstance.h"
#include "Engine/GameViewportClient.h"
#include "Engine/World.h"
#include "GameFramework/GameUserSettings.h"
#include "GenericPlatform/GenericPlatformMisc.h"
#include "HAL/FileManager.h"
#include "HAL/IConsoleManager.h"
#include "HAL/PlatformTime.h"
#include "Kismet/GameplayStatics.h"
#include "Misc/App.h"
#include "Misc/CommandLine.h"
#include "Misc/FileHelper.h"
#include "Misc/Paths.h"
#include "RHI.h"
#include "UnrealClient.h"

namespace RacingCapture
{
	FPose ComputeCarPose(const FVector& Centre, const FVector& Forward, float YawDeg, float DistanceM, float HeightM, float PitchDeg)
	{
		// Gauche de la voiture : meme convention que ComputePose (lacet 90 = cote gauche, sens trigonometrique vu de dessus).
		const FVector Left = FVector(Forward.Y, -Forward.X, 0.0).GetSafeNormal();
		const float Yaw = FMath::DegreesToRadians(YawDeg);
		const FVector Direction = Forward * FMath::Cos(Yaw) + Left * FMath::Sin(Yaw);
		FPose Pose;
		Pose.Location = Centre + Direction * (DistanceM * 100.0) + FVector(0, 0, HeightM * 100.0);
		const FVector Target = Centre + FVector(0, 0, 40.0);
		Pose.Rotation = FRotationMatrix::MakeFromX(Target - Pose.Location).Rotator();
		Pose.Rotation.Pitch += PitchDeg;
		return Pose;
	}

	FPose ComputePose(const FRoadPoint& Here, const FRoadPoint& Ahead, float OffsetM, float HeightM, float PitchDeg)
	{
		const FVector Left = FVector(Here.Forward.Y, -Here.Forward.X, 0.0).GetSafeNormal();
		FPose Pose;
		Pose.Location = Here.Center + Left * (OffsetM * 100.0) + FVector(0, 0, HeightM * 100.0);
		const FVector Target = Ahead.Center + FVector(0, 0, HeightM * 100.0);
		Pose.Rotation = FRotationMatrix::MakeFromX(Target - Pose.Location).Rotator();
		Pose.Rotation.Pitch += PitchDeg;
		return Pose;
	}

	bool IsRequested(FString* Path)
	{
		FString Value;
		const bool bFound = FParse::Value(FCommandLine::Get(), TEXT("-rgcapture="), Value) && !Value.IsEmpty();
		if (bFound && Path) *Path = Value;
		return bFound;
	}
}

ARacingCaptureDirector::ARacingCaptureDirector()
{
	PrimaryActorTick.bCanEverTick = true;
	PrimaryActorTick.TickGroup = TG_PostUpdateWork;
}

bool ARacingCaptureDirector::LoadTask(const FString& Path)
{
	FString Text;
	TSharedPtr<FJsonObject> Root;
	if (!FFileHelper::LoadFileToString(Text, *Path) || !FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Text), Root) || !Root.IsValid())
	{
		UE_LOG(LogRacingRender, Error, TEXT("RG_CAPTURE tache illisible : %s"), *Path);
		return false;
	}
	Root->TryGetStringField(TEXT("outDir"), OutDir);
	Root->TryGetStringField(TEXT("prefix"), Prefix);
	Root->TryGetStringField(TEXT("listCVars"), ListCVars);
	double N = 0;
	if (Root->TryGetNumberField(TEXT("quality"), N)) Quality = static_cast<int32>(N);
	if (Root->TryGetNumberField(TEXT("width"), N)) Width = static_cast<int32>(N);
	if (Root->TryGetNumberField(TEXT("height"), N)) Height = static_cast<int32>(N);
	if (Root->TryGetNumberField(TEXT("fovVerticalDeg"), N)) FovVerticalDeg = static_cast<float>(N);
	if (Root->TryGetNumberField(TEXT("settleFrames"), N)) SettleFrames = static_cast<int32>(N);
	if (Root->TryGetNumberField(TEXT("viewFrames"), N)) ViewFrames = static_cast<int32>(N);
	if (Root->TryGetNumberField(TEXT("gpuFrames"), N)) GpuFrames = FMath::Max(1, static_cast<int32>(N));
	// null ou absent : pas de forcage (NaN).
	if (Root->TryGetNumberField(TEXT("cloudCover"), N)) CloudCover = static_cast<float>(N);
	if (Root->TryGetNumberField(TEXT("rain"), N)) Rain = static_cast<float>(N);
	if (Root->TryGetNumberField(TEXT("heat"), N)) Heat = static_cast<float>(N);
	if (Root->TryGetNumberField(TEXT("discC"), N)) DiscTempC = static_cast<float>(N);
	if (Root->TryGetNumberField(TEXT("dirt"), N)) DirtForce = static_cast<float>(N);
	if (Root->TryGetNumberField(TEXT("wiper"), N)) WiperSweep = static_cast<float>(N);
	if (Root->TryGetNumberField(TEXT("damage"), N)) DamageWeight = static_cast<float>(N);
	if (Root->TryGetNumberField(TEXT("detach"), N)) DamageDetach = static_cast<float>(N);
	if (Root->TryGetNumberField(TEXT("wiperPresses"), N)) WiperPresses = static_cast<int32>(N);
	if (Root->TryGetNumberField(TEXT("wiperKey"), N)) WiperKey = static_cast<int32>(N);
	if (Root->TryGetNumberField(TEXT("opponents"), N)) Opponents = static_cast<int32>(N);
	if (Root->TryGetNumberField(TEXT("perfOverlay"), N)) PerfOverlay = static_cast<int32>(N);
	const TArray<TSharedPtr<FJsonValue>>* List = nullptr;
	if (Root->TryGetArrayField(TEXT("exec"), List))
		for (const TSharedPtr<FJsonValue>& V : *List) { FString S; if (V->TryGetString(S) && !S.IsEmpty()) Exec.Add(S); }
	if (Root->TryGetArrayField(TEXT("views"), List))
	{
		for (const TSharedPtr<FJsonValue>& V : *List)
		{
			const TSharedPtr<FJsonObject> O = V->AsObject();
			if (!O.IsValid()) continue;
			FView View;
			O->TryGetStringField(TEXT("name"), View.Name);
			if (O->TryGetNumberField(TEXT("station"), View.StationNumber)) {}
			else if (O->TryGetStringField(TEXT("station"), View.StationText)) View.bStartStation = View.StationText.Equals(TEXT("StartStation"), ESearchCase::IgnoreCase);
			double D = 0;
			if (O->TryGetNumberField(TEXT("offset"), D)) View.Offset = static_cast<float>(D);
			if (O->TryGetNumberField(TEXT("height"), D)) View.Height = static_cast<float>(D);
			if (O->TryGetNumberField(TEXT("lookAhead"), D)) View.LookAhead = static_cast<float>(D);
			if (O->TryGetNumberField(TEXT("pitchDeg"), D)) View.PitchDeg = static_cast<float>(D);
			O->TryGetBoolField(TEXT("cockpit"), View.bCockpit);
			O->TryGetBoolField(TEXT("retro"), View.bRetro);
			if (O->TryGetNumberField(TEXT("viewIndex"), D)) View.HostViewIndex = static_cast<int32>(D);
			if (View.bRetro) View.bCockpit = true;
			const TSharedPtr<FJsonObject>* Car = nullptr;
			if (O->TryGetObjectField(TEXT("car"), Car) && Car->IsValid())
			{
				View.bCar = true;
				if ((*Car)->TryGetNumberField(TEXT("yawDeg"), D)) View.CarYaw = static_cast<float>(D);
				if ((*Car)->TryGetNumberField(TEXT("distanceM"), D)) View.CarDistance = static_cast<float>(D);
				if ((*Car)->TryGetNumberField(TEXT("heightM"), D)) View.CarHeight = static_cast<float>(D);
				if ((*Car)->TryGetNumberField(TEXT("pitchDeg"), D)) View.CarPitch = static_cast<float>(D);
			}
			Views.Add(View);
		}
	}
	if (OutDir.IsEmpty() || Prefix.IsEmpty() || Views.Num() == 0)
	{
		UE_LOG(LogRacingRender, Error, TEXT("RG_CAPTURE tache incomplete : %s"), *Path);
		return false;
	}
	IFileManager::Get().MakeDirectory(*OutDir, true);

	// Mode capture : pas de limite de cadence ni de synchronisation verticale ; qualite demandee.
	RacingRender::SetCVar(TEXT("t.MaxFPS"), 0.f);
	RacingRender::SetCVar(TEXT("r.VSync"), 0.f);
	if (UGameUserSettings* Settings = GEngine ? GEngine->GetGameUserSettings() : nullptr)
	{
		Settings->SetOverallScalabilityLevel(Quality);
		Settings->ApplySettings(false);
	}
	if (PerfOverlay >= 0) RacingRender::SetSetting(RG_HOST_RENDER_SETTING_PERF_OVERLAY, PerfOverlay);
	RacingRender::ApplyQuality(Quality, Env);
	bTaskOk = true;
	return true;
}

URacingHostSubsystem* ARacingCaptureDirector::GetHostSubsystem() const
{
	const UGameInstance* Instance = GetWorld() ? GetWorld()->GetGameInstance() : nullptr;
	return Instance ? Instance->GetSubsystem<URacingHostSubsystem>() : nullptr;
}

ARacingCarPawn* ARacingCaptureDirector::FindPawn() const
{
	return Cast<ARacingCarPawn>(UGameplayStatics::GetPlayerPawn(this, 0));
}

FString ARacingCaptureDirector::PngPath(const FView& View) const
{
	return FPaths::Combine(OutDir, FString::Printf(TEXT("%s-%s.png"), *Prefix, *View.Name));
}

void ARacingCaptureDirector::Fail(const FString& Why)
{
	UE_LOG(LogRacingRender, Error, TEXT("RG_CAPTURE %s echec %s"), ViewIndex < Views.Num() ? *Views[ViewIndex].Name : TEXT("-"), *Why);
	++Failures;
}

void ARacingCaptureDirector::Finish()
{
	const FString GpuFile = FPaths::Combine(OutDir, TEXT("gpu.txt"));
	FString Existing;
	FFileHelper::LoadFileToString(Existing, *GpuFile);
	for (const FString& Line : GpuLines) Existing += Line + TEXT("\n");
	FFileHelper::SaveStringToFile(Existing, *GpuFile, FFileHelper::EEncodingOptions::ForceUTF8WithoutBOM);
	UE_LOG(LogRacingRender, Log, TEXT("RG_CAPTURE fin vues=%d echecs=%d"), Views.Num(), Failures);
	Stage = EStage::Done;
	FPlatformMisc::RequestExitWithStatus(false, Failures > 0 ? 1 : 0);
}

bool ARacingCaptureDirector::PoseView(const FView& View)
{
	URacingHostSubsystem* Host = GetHostSubsystem();
	ARacingCarPawn* Pawn = FindPawn();
	const rg_session_info* Info = Host ? Host->GetSessionInfo() : nullptr;
	if (!Host || !Pawn || !Info) { Fail(TEXT("hote ou voiture absents")); return false; }
	if (View.bCockpit)
	{
		Pawn->ClearCameraOverride();
		return true;
	}
	if (View.bCar)
	{
		const FVector Forward = FVector(Pawn->GetActorForwardVector().X, Pawn->GetActorForwardVector().Y, 0.0).GetSafeNormal();
		const RacingCapture::FPose Pose = RacingCapture::ComputeCarPose(Pawn->GetActorLocation(), Forward, View.CarYaw, View.CarDistance, View.CarHeight, View.CarPitch);
		Pawn->SetCameraOverride(Pose.Location, Pose.Rotation, FovVerticalDeg);
		return true;
	}
	float Station;
	if (View.bStartStation) Station = Info->stage.start_station_m;
	else if (View.StationNumber < 1.0) Station = static_cast<float>(View.StationNumber) * Info->stage.road_length_m;
	else Station = static_cast<float>(View.StationNumber);
	RacingCapture::FRoadPoint Here, Ahead;
	if (!Host->RoadFrame(Station, Here.Center, Here.Forward) || !Host->RoadFrame(Station + View.LookAhead, Ahead.Center, Ahead.Forward))
	{
		Fail(TEXT("repere de route indisponible"));
		return false;
	}
	const RacingCapture::FPose Pose = RacingCapture::ComputePose(Here, Ahead, View.Offset, View.Height, View.PitchDeg);
	Pawn->SetCameraOverride(Pose.Location, Pose.Rotation, FovVerticalDeg);
	return true;
}

void ARacingCaptureDirector::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	if (!bTaskOk || Stage == EStage::Done) return;

	switch (Stage)
	{
	case EStage::WaitHost:
	{
		const URacingHostSubsystem* Host = GetHostSubsystem();
		if (Host && Host->GetLastView())
		{
			Counter = 0;
			Stage = EStage::Settle;
			// Fenetre agrandie par l'echelle DPI du systeme : taille forcee en pixels.
			FVector2D Size = FVector2D::ZeroVector;
			if (GEngine && GEngine->GameViewport) GEngine->GameViewport->GetViewportSize(Size);
			if (GEngine && (FMath::RoundToInt(Size.X) != Width || FMath::RoundToInt(Size.Y) != Height))
				GEngine->Exec(GetWorld(), *FString::Printf(TEXT("r.SetRes %dx%dw"), Width, Height));
		}
		else if (++Counter > 3000)
		{
			Fail(TEXT("hote sans image"));
			Finish();
		}
		break;
	}
	case EStage::Settle:
		// Un appui toutes les 10 images, comme le joueur : l'hôte voit autant de fronts.
		if ((Counter + 1) % 10 == 0 && (Counter + 1) / 10 <= WiperPresses)
			if (URacingHostSubsystem* Host = GetHostSubsystem()) Host->NotifyKey(WiperKey);
		if (++Counter >= SettleFrames)
		{
			for (const FString& Cmd : Exec)
			{
				if (GEngine) GEngine->Exec(GetWorld(), *Cmd);
			}
			if (!ListCVars.IsEmpty())
			{
				IConsoleManager::Get().ForEachConsoleObjectThatStartsWith(FConsoleObjectVisitor::CreateLambda([](const TCHAR* Name, IConsoleObject* Obj)
				{
					if (const IConsoleVariable* Var = Obj->AsVariable())
						UE_LOG(LogRacingRender, Log, TEXT("RG_CVAR %s=%s"), Name, *Var->GetString());
				}), *ListCVars);
			}
			if (Opponents > 0)
			{
				TArray<AActor*> Cars;
				UGameplayStatics::GetAllActorsOfClass(this, ARacingOpponentPawn::StaticClass(), Cars);
				UE_LOG(LogRacingRender, Log, TEXT("RG_CAPTURE adversaires=%d (attendus %d)"), Cars.Num(), Opponents);
				const ARacingCarPawn* Player = FindPawn();
				for (const AActor* Car : Cars)
				{
					const FVector Local = Player ? Player->GetActorTransform().InverseTransformPosition(Car->GetActorLocation()) : FVector::ZeroVector;
					UE_LOG(LogRacingRender, Log, TEXT("RG_CAPTURE adversaire %s relatif au joueur (cm) = %s"), *Car->GetName(), *Local.ToCompactString());
				}
				if (Cars.Num() != Opponents) Fail(TEXT("nombre d'adversaires affichés différent de la tâche"));
			}
			if (Env) Env->SetOverrides(CloudCover, Rain, Heat);
			if (ARacingCarPawn* Pawn = FindPawn()) Pawn->SetSurfaceOverrides(DiscTempC, DirtForce);
			if (ARacingCarPawn* Pawn = FindPawn()) Pawn->SetWiperOverride(WiperSweep);
			if (ARacingCarPawn* Pawn = FindPawn()) Pawn->SetDamageOverride(DamageWeight, DamageDetach);
			ViewIndex = 0;
			Stage = EStage::Pose;
		}
		break;
	case EStage::Pose:
		if (ViewIndex >= Views.Num()) { Finish(); break; }
		if (!PoseView(Views[ViewIndex])) { ++ViewIndex; break; }
		Counter = 0; Samples = 0; GpuSum = 0.0; ImageSum = 0.0; CockpitTries = 0;
		Stage = Views[ViewIndex].bCockpit ? EStage::Cockpit : EStage::Wait;
		break;
	case EStage::Cockpit:
	{
		// « Vue suivante » (HostAction 1) jusqu'à la vue intérieure, comme la touche caméra du joueur.
		URacingHostSubsystem* Host = GetHostSubsystem();
		const rg_frame_view* Last = Host ? Host->GetLastView() : nullptr;
		if (Last && Last->camera.view_index == Views[ViewIndex].HostViewIndex && Last->camera.free_active == 0)
		{
			UE_LOG(LogRacingRender, Log, TEXT("RG_CAPTURE %s vue interieure champ=%.1f deg position=(%.0f, %.0f, %.0f)"), *Views[ViewIndex].Name,
				Last->camera.fov_degrees, Last->camera.pose.position.x, Last->camera.pose.position.y, Last->camera.pose.position.z);
			if (Views[ViewIndex].bRetro)
			{
				// Retroviseur central : position interieure de l'hote, visee sur le noeud (suivi a chaque image), champ vertical 40 deg.
				ARacingCarPawn* Pawn = FindPawn();
				if (!Pawn || !Pawn->SetCenterMirrorView(40.f))
				{
					Fail(TEXT("retroviseur central absent"));
					++ViewIndex;
					Stage = EStage::Pose;
					break;
				}
			}
			Counter = 0;
			Stage = EStage::Wait;
		}
		else if (++Counter % 15 == 0)
		{
			if (!Host || ++CockpitTries > 4)
			{
				Fail(TEXT("vue interieure non atteinte"));
				++ViewIndex;
				Stage = EStage::Pose;
			}
			else Host->SendAction(1);
		}
		break;
	}
	case EStage::Wait:
		++Counter;
		if (Counter > ViewFrames - GpuFrames)
		{
			GpuSum += FPlatformTime::ToMilliseconds(RHIGetGPUFrameCycles());
			ImageSum += FApp::GetDeltaTime() * 1000.0;
			++Samples;
		}
		if (Counter >= ViewFrames && Samples > 0) Stage = EStage::Shot;
		break;
	case EStage::Shot:
	{
		GpuMs = GpuSum / Samples;
		ImageMs = ImageSum / Samples;
		const FString Path = PngPath(Views[ViewIndex]);
		IFileManager::Get().Delete(*Path, false, true, true);
		// Overlay forcé : l'image garde l'interface (sinon la capture la masque).
		FScreenshotRequest::RequestScreenshot(Path, PerfOverlay == 1, false);
		// Balais à l'image capturée (le fichier s'écrit quelques images plus tard).
		const URacingHostSubsystem* Host = GetHostSubsystem();
		const rg_frame_view* Last = Host ? Host->GetLastView() : nullptr;
		FBox Mirror;
		const ARacingCarPawn* Pawn = FindPawn();
		if (Views[ViewIndex].bRetro && Last && Pawn && Pawn->GetCenterMirrorBox(Mirror))
		{
			// Ecart du retroviseur a l'axe de la camera pilote (azimut positif a droite, site positif vers le haut).
			const rg_quat& Q = Last->camera.pose.rotation;
			const rg_vec3& P = Last->camera.pose.position;
			const FVector Local = FQuat(Q.x, Q.y, Q.z, Q.w).GetNormalized().UnrotateVector(Mirror.GetCenter() - FVector(P.x, P.y, P.z));
			UE_LOG(LogRacingRender, Log, TEXT("RG_CAPTURE %s retroviseur distance=%.1f cm azimut=%.1f deg site=%.1f deg taille=(%.1f, %.1f, %.1f) cm"), *Views[ViewIndex].Name,
				Local.Size(), FMath::RadiansToDegrees(FMath::Atan2(Local.Y, Local.X)), FMath::RadiansToDegrees(FMath::Atan2(Local.Z, Local.Size2D())),
				Mirror.GetSize().X, Mirror.GetSize().Y, Mirror.GetSize().Z);
		}
		if (Last && Last->wipers.blade_count > 0)
			UE_LOG(LogRacingRender, Log, TEXT("RG_CAPTURE %s balais=%d angle mene=%.1f deg"), *Views[ViewIndex].Name, Last->wipers.blade_count,
				FMath::RadiansToDegrees(Last->wipers.drive_angles_rad.x));
		Counter = 0;
		Stage = EStage::WaitFile;
		break;
	}
	case EStage::WaitFile:
	{
		const FView& View = Views[ViewIndex];
		if (!FScreenshotRequest::IsScreenshotRequested() && IFileManager::Get().FileExists(*PngPath(View)) && IFileManager::Get().FileSize(*PngPath(View)) > 0)
		{
			FVector2D Size = FVector2D::ZeroVector;
			if (GEngine && GEngine->GameViewport) GEngine->GameViewport->GetViewportSize(Size);
			if (FMath::RoundToInt(Size.X) != Width || FMath::RoundToInt(Size.Y) != Height)
			{
				UE_LOG(LogRacingRender, Error, TEXT("RG_CAPTURE %s taille du viewport %dx%d au lieu de %dx%d"), *View.Name, static_cast<int32>(FMath::RoundToInt(Size.X)), static_cast<int32>(FMath::RoundToInt(Size.Y)), Width, Height);
				++Failures;
			}
			UE_LOG(LogRacingRender, Log, TEXT("RG_CAPTURE %s ok gpu_ms=%.3f image_ms=%.3f taille=%dx%d %s"), *View.Name, GpuMs, ImageMs,
				static_cast<int32>(FMath::RoundToInt(Size.X)), static_cast<int32>(FMath::RoundToInt(Size.Y)), Env ? *Env->Describe() : TEXT(""));
			GpuLines.Add(FString::Printf(TEXT("%s-%s gpu_ms=%.3f image_ms=%.3f"), *Prefix, *View.Name, GpuMs, ImageMs));
			++ViewIndex;
			Stage = EStage::Pose;
		}
		else if (++Counter > 300)
		{
			Fail(TEXT("PNG non ecrit"));
			++ViewIndex;
			Stage = EStage::Pose;
		}
		break;
	}
	case EStage::Done: break;
	default: break;
	}
}
