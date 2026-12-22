#include "RacingGameStrict.h"
#include "RacingHostSubsystem.h"
#include "RacingCarPawn.h"
#include "RacingHostSettings.h"
#include "RacingKeyboard.h"
#include "RacingRenderQuality.h"
#include "RacingRenderSchedule.h"
#include "RacingRenderSettings.h"
#include "RacingReplayCameras.h"
#include "RacingReplayRenderer.h"
#include "Misc/Paths.h"
#include "Misc/CommandLine.h"
#include "Misc/Parse.h"
#include "Misc/FileHelper.h"
#include "Engine/Engine.h"
#include "Engine/GameInstance.h"
#include "GameFramework/PlayerController.h"
#include "Camera/PlayerCameraManager.h"
#include "GameFramework/GameUserSettings.h"

void URacingHostSubsystem::Deinitialize()
{
	DestroyHost();
	Api.Unload();
	Super::Deinitialize();
}

void URacingHostSubsystem::HostLog(int32 Level, const char* Message, void* User)
{
	if (URacingHostSubsystem* Self = static_cast<URacingHostSubsystem*>(User))
	{
		Self->LogQueue.Enqueue(TPair<int32, FString>(Level, FString(UTF8_TO_TCHAR(Message))));
	}
}

int32 URacingHostSubsystem::HostIsKeyDown(int32 KeyCode, void* User)
{
	const URacingHostSubsystem* Self = static_cast<const URacingHostSubsystem*>(User);
	return Self && Self->bKeyboardEnabled && Self->bFocused && RacingKeyboard::IsKeyDown(KeyCode) ? 1 : 0;
}

void URacingHostSubsystem::FlushLog()
{
	TPair<int32, FString> Entry;
	while (LogQueue.Dequeue(Entry))
	{
		switch (Entry.Key)
		{
		case 2: UE_LOG(LogRacingHost, Error, TEXT("[hote] %s"), *Entry.Value); break;
		case 1: UE_LOG(LogRacingHost, Warning, TEXT("[hote] %s"), *Entry.Value); break;
		default: UE_LOG(LogRacingHost, Log, TEXT("[hote] %s"), *Entry.Value); break;
		}
	}
}

struct URacingHostSubsystem::FOptionStrings
{
	// Chaîne UTF-8 terminée par 0 ; vide = NULL pour l'hôte.
	struct FUtf8
	{
		TArray<ANSICHAR> Data;
		void Set(const FString& Text)
		{
			Data.Reset();
			if (Text.IsEmpty()) return;
			const FTCHARToUTF8 Converted(*Text);
			Data.Append(Converted.Get(), Converted.Length());
			Data.Add('\0');
		}
		const char* Get() const { return Data.Num() > 0 ? Data.GetData() : nullptr; }
	};
	FUtf8 Content, UserData, Vehicle, Stage, Session, Link;
};

void URacingHostSubsystem::FillOptions(FOptionStrings& Strings, rg_host_options& Options, void* Hwnd, bool bAudio) const
{
	const URacingHostSettings* Settings = GetDefault<URacingHostSettings>();
	FString SessionPath, LinkName;
	FParse::Value(FCommandLine::Get(), TEXT("-session="), SessionPath);
	FParse::Value(FCommandLine::Get(), TEXT("-link="), LinkName);

	Strings.Content.Set(URacingHostSettings::ResolveProjectPath(Settings->ContentRoot));
	if (!Settings->UserDataDir.IsEmpty()) Strings.UserData.Set(URacingHostSettings::ResolveProjectPath(Settings->UserDataDir));
	Strings.Vehicle.Set(Settings->VehicleId);
	Strings.Stage.Set(Settings->StageId);
	Strings.Session.Set(SessionPath);
	Strings.Link.Set(LinkName);

	Options = {};
	Options.struct_size = sizeof(Options);
	Options.content_root = Strings.Content.Get();
	Options.user_data_dir = Strings.UserData.Get();   // NULL : dossier du moteur Unreal
	Options.vehicle_id = Strings.Vehicle.Get();
	Options.stage_id = Strings.Stage.Get();
	Options.session_path = Strings.Session.Get();
	Options.link_name = Strings.Link.Get();
	Options.window_handle = Hwnd;
	Options.engine = 1;
	Options.audio = bAudio ? 1 : 0;
	Options.focused = 1;
	Options.owns_user_data = Hwnd ? 1 : 0;   // verrou du dossier seulement avec une fenetre (essais : 0)
	// Rejeu a pas fixe (refuse sans rejeu), impose par le rendu hors ligne.
	Options.offline_step = FParse::Param(FCommandLine::Get(), TEXT("rgofflinestep")) || RacingReplayRender::IsRequested() ? 1 : 0;
	// Caméras de rejeu (TV, poursuite, embarquée) tenues par l'hôte (API 14) ; le rendu hors ligne les demande aussi.
	Options.replay_cameras = RacingReplayCameras::IsRequested() || RacingReplayRender::IsRequested() ? 1 : 0;
	Options.simulated_controls = bSimulatedControls ? 1 : 0;
	Options.is_key_down = &URacingHostSubsystem::HostIsKeyDown;   // lit le clavier seulement si la fenetre a le focus
	Options.log = &URacingHostSubsystem::HostLog;
	Options.user = const_cast<URacingHostSubsystem*>(this);
}

bool URacingHostSubsystem::ResolveSession(FString& OutVehicleId, FString& OutStageId)
{
	const URacingHostSettings* Settings = GetDefault<URacingHostSettings>();
	if (!Api.IsLoaded() && !Api.Load(URacingHostSettings::ResolveProjectPath(Settings->HostDll)))
	{
		StatusMessage = TEXT("Hote natif introuvable ou incompatible (voir le journal)");
		return false;
	}
	FOptionStrings Strings;
	rg_host_options Options;
	FillOptions(Strings, Options, nullptr, false);
	char Vehicle[256] = {};
	char Stage[256] = {};
	const int32 Rc = Api.SessionResolve(&Options, Vehicle, sizeof Vehicle, Stage, sizeof Stage);
	FlushLog();
	if (Rc < 0)
	{
		StatusMessage = Api.GetLastError();
		UE_LOG(LogRacingHost, Error, TEXT("rg_session_resolve a echoue (%d) : %s"), Rc, *StatusMessage);
		return false;
	}
	OutVehicleId = FString(UTF8_TO_TCHAR(Vehicle));
	OutStageId = FString(UTF8_TO_TCHAR(Stage));
	return true;
}

bool URacingHostSubsystem::CreateHost(void* Hwnd, bool bAudio)
{
	if (Host)
	{
		UE_LOG(LogRacingHost, Warning, TEXT("CreateHost : hote deja cree"));
		return true;
	}
	const URacingHostSettings* Settings = GetDefault<URacingHostSettings>();
	if (!Api.IsLoaded() && !Api.Load(URacingHostSettings::ResolveProjectPath(Settings->HostDll)))
	{
		return false;
	}

	FOptionStrings Strings;
	rg_host_options Options;
	FillOptions(Strings, Options, Hwnd, bAudio);

	// Requete de session journalisee telle quelle (conditions, eau initiale, gomme) : preuve des planches.
	FString SessionJson;
	if (Options.session_path && FFileHelper::LoadFileToString(SessionJson, UTF8_TO_TCHAR(Options.session_path)))
	{
		SessionJson.ReplaceInline(TEXT("\r"), TEXT(""));
		SessionJson.ReplaceInline(TEXT("\n"), TEXT(" "));
		UE_LOG(LogRacingHost, Log, TEXT("Requete de session : %s"), *SessionJson);
	}

	const int32 Rc = Api.Create(&Options, &Host);
	FlushLog();
	if (Rc < 0)
	{
		StatusMessage = Api.GetLastError();   // verrou refuse (RG_E_STATE) compris : affiche par le HUD
		UE_LOG(LogRacingHost, Error, TEXT("rg_host_create a echoue (%d) : %s"), Rc, *StatusMessage);
		Host = nullptr;
		return false;
	}
	bKeyboardEnabled = Hwnd != nullptr;   // -nullrhi et tests : aucune entree
	bFocused = true;
	View = MakeUnique<rg_frame_view>();
	FMemory::Memzero(*View);
	UE_LOG(LogRacingHost, Log, TEXT("Hote cree (audio %d, hwnd %s)"), Options.audio, Hwnd ? TEXT("oui") : TEXT("non"));
	if (Options.offline_step) UE_LOG(LogRacingHost, Log, TEXT("RG_OFFLINE rejeu a pas fixe (-rgofflinestep)"));
	return true;
}

bool URacingHostSubsystem::StartHost()
{
	if (!Host || bStarted) return false;
	SendWiperGeometry();
	const int32 Rc = Api.Start(Host);
	FlushLog();
	if (Rc < 0)
	{
		UE_LOG(LogRacingHost, Error, TEXT("rg_host_start a echoue (%d) : %s"), Rc, *Api.GetLastError());
		return false;
	}
	bStarted = true;
	Api.SessionInfo(Host, &SessionInfo);
	ReadTracksideBindings();
	UE_LOG(LogRacingHost, Log, TEXT("Hote demarre"));
	return true;
}

void URacingHostSubsystem::ReadTracksideBindings()
{
	TracksideBindingTable.Reset();
	if (!Host || !Api.TracksideBindings) return;
	const int32 Count = Api.TracksideBindings(Host, nullptr, 0);
	if (Count <= 0) return;
	TracksideBindingTable.SetNumUninitialized(Count);
	const int32 Copied = Api.TracksideBindings(Host, TracksideBindingTable.GetData(), Count);
	if (Copied != Count)
	{
		UE_LOG(LogRacingHost, Warning, TEXT("Table de liaison : %d entrees lues sur %d"), FMath::Max(Copied, 0), Count);
		TracksideBindingTable.SetNum(FMath::Max(Copied, 0));
	}
}

void URacingHostSubsystem::SendWiperGeometry()
{
	const rg_session_info* Info = nullptr;
	if (!Api.SetWiperGeometry || Api.SessionInfo(Host, &Info) < 0 || !Info) return;
	const rg_vehicle_visual_info* Visual = GetVehicleVisual(0);
	rg_wiper_geometry Geometry;
	RacingVehicleScene::FScene Scene;
	if (!Visual || !DescribeVehicle(UTF8_TO_TCHAR(Info->vehicle.id ? Info->vehicle.id : ""), Scene)
		|| !ARacingCarPawn::ReadWiperGeometry(Info->vehicle, *Visual, Scene, Geometry)) return;
	const int32 Rc = Api.SetWiperGeometry(Host, &Geometry);
	if (Rc < 0)
	{
		UE_LOG(LogRacingHost, Error, TEXT("rg_host_set_wiper_geometry a echoue (%d) : %s"), Rc, *Api.GetLastError());
		return;
	}
	for (int32 i = 0; i < Geometry.blade_count; ++i)
	{
		const rg_wiper_blade_geometry& Blade = Geometry.blades[i];
		UE_LOG(LogRacingHost, Log, TEXT("RG_WIPERS balai %d pivot ISO=(%.3f, %.3f, %.3f) m vitre=(%.4f, %.4f, %.4f, %.4f) moteur=(%.3f, %.3f, %.3f)"), i,
			Blade.pivot_body_m.x, Blade.pivot_body_m.y, Blade.pivot_body_m.z, Blade.glass_from_body.x, Blade.glass_from_body.y,
			Blade.glass_from_body.z, Blade.glass_from_body.w, Geometry.motor_body_m.x, Geometry.motor_body_m.y, Geometry.motor_body_m.z);
	}
}

const rg_frame_view* URacingHostSubsystem::TickHost(float Dt)
{
	if (!Host || !bStarted) return nullptr;
	// Écouteur audio : pose de la caméra active, avant chaque tick (comme les ancrages, repère du moteur).
	if (const UGameInstance* Instance = GetGameInstance())
		if (const APlayerController* Controller = Instance->GetFirstLocalPlayerController())
			if (const APlayerCameraManager* Camera = Controller->PlayerCameraManager)
			{
				const FRotator Rotation = Camera->GetCameraRotation();
				SetViewer(Camera->GetCameraLocation(), Rotation.RotateVector(FVector::ForwardVector), Rotation.RotateVector(FVector::UpVector));
			}
	const int32 Rc = Api.Tick(Host, Dt, View.Get());
	if (Rc < 0)
	{
		UE_LOG(LogRacingHost, Error, TEXT("rg_host_tick a echoue (%d) : %s"), Rc, *Api.GetLastError());
		FlushLog();
		return nullptr;
	}
	if (TickCount++ % 300 == 0)
	{
		UE_LOG(LogRacingHost, Log, TEXT("Tick hote : image %lld, tick physique %lld"), TickCount, View->tick);
	}
	rg_host_event Event;
	while (Api.NextEvent(Host, &Event) == 1)
	{
		if (Event.kind == RG_EVENT_QUIT_REQUESTED)
		{
			UE_LOG(LogRacingHost, Log, TEXT("Sortie demandee par l'hote"));
			FPlatformMisc::RequestExit(false);
		}
		else if (Event.kind == RG_EVENT_NOTICE)
		{
			Event.text.items[sizeof(Event.text.items) - 1] = 0;
			Notice = FString(UTF8_TO_TCHAR(reinterpret_cast<const char*>(Event.text.items)));
			NoticeUntilSeconds = FPlatformTime::Seconds() + 2.0;
		}
		else if (Event.kind == RG_EVENT_SIMULATION_FAULT)
		{
			Event.text.items[sizeof(Event.text.items) - 1] = 0;
			FaultDetail = FString(UTF8_TO_TCHAR(reinterpret_cast<const char*>(Event.text.items)));
		}
		else if (Event.kind == RG_EVENT_COCKPIT)
		{
			Event.text.items[sizeof(Event.text.items) - 1] = 0;
			if (PendingCockpitMessages.Num() >= 8) PendingCockpitMessages.RemoveAt(0);
			PendingCockpitMessages.Add(FString(UTF8_TO_TCHAR(reinterpret_cast<const char*>(Event.text.items))));
		}
		else if (Event.kind == RG_EVENT_ACTION && (Event.action == RG_ACTION_DASHBOARD_PAGE_NEXT || Event.action == RG_ACTION_DASHBOARD_PAGE_PREVIOUS))
		{
			PendingPageSteps += Event.action == RG_ACTION_DASHBOARD_PAGE_NEXT ? 1 : -1;
		}
		else if (Event.kind == RG_EVENT_ACTION && Event.action == 3)
		{
			// HostAction.ToggleTelemetryPanel : l'hôte tient l'état du panneau (view.telemetry_panel_visible) ; l'événement n'a pas d'autre effet.
		}
		else
		{
			UE_LOG(LogRacingHost, Log, TEXT("Evenement hote : kind=%d action=%d value=%f"), (int32)Event.kind, (int32)Event.action, (double)Event.value);
		}
	}
	FlushLog();
	bHasView = true;
	RacingRender::PresentSchedule(View->render_schedule);
	if (View->ground.skid_point_count > 0 && Api.SkidPoints)
	{
		const int32 Available = Api.SkidPoints(Host, nullptr, 0);
		if (Available > 0)
		{
			const int32 Start = PendingSkidPoints.AddUninitialized(Available);
			const int32 Copied = Api.SkidPoints(Host, PendingSkidPoints.GetData() + Start, Available);
			PendingSkidPoints.SetNum(Start + FMath::Max(Copied, 0));
			constexpr int32 MaxPendingSkidPoints = 65536;
			if (PendingSkidPoints.Num() > MaxPendingSkidPoints)
			{
				PendingSkidPoints.RemoveAt(0, PendingSkidPoints.Num() - MaxPendingSkidPoints);
			}
		}
	}
	if (Api.TracksideObjects)
	{
		const int32 Available = Api.TracksideObjects(Host, nullptr, 0);
		TracksideObjectPoses.SetNumUninitialized(FMath::Max(Available, 0));
		if (Available > 0)
		{
			const int32 Copied = Api.TracksideObjects(Host, TracksideObjectPoses.GetData(), Available);
			TracksideObjectPoses.SetNum(FMath::Max(Copied, 0));
		}
	}
	return View.Get();
}

bool URacingHostSubsystem::GetRoadOverlay(rg_road_overlay_info& Out) const
{
	if (!Host || !Api.RoadOverlay) return false;
	Out = rg_road_overlay_info{};
	Out.struct_size = sizeof(rg_road_overlay_info);
	const int32 Rc = Api.RoadOverlay(Host, &Out);
	if (Rc < 0)
	{
		static bool bErrorLogged = false;
		if (!bErrorLogged)
		{
			bErrorLogged = true;
			UE_LOG(LogRacingHost, Error, TEXT("rg_host_road_overlay a echoue (%d) : %s"), Rc, *Api.GetLastError());
		}
		return false;
	}
	return true;
}

int32 URacingHostSubsystem::CopyRoadTexture(int32 Kind, TArray<uint8>& Out) const
{
	Out.Reset();
	if (!Host || !Api.CopyRoadTexture) return 0;
	const int32 Size = Api.CopyRoadTexture(Host, Kind, nullptr, 0);
	if (Size <= 0)
	{
		if (Size < 0) UE_LOG(LogRacingHost, Error, TEXT("rg_host_copy_road_texture (taille, %d) a echoue : %s"), Kind, *Api.GetLastError());
		return Size;
	}
	Out.SetNumUninitialized(Size);
	const int32 Written = Api.CopyRoadTexture(Host, Kind, Out.GetData(), Size);
	if (Written < 0)
	{
		UE_LOG(LogRacingHost, Error, TEXT("rg_host_copy_road_texture (copie, %d) a echoue : %s"), Kind, *Api.GetLastError());
		Out.Reset();
		return Written;
	}
	Out.SetNum(FMath::Min(Written, Size));
	return Out.Num();
}

int32 URacingHostSubsystem::CopyFfbTelemetry(rg_ffb_sample* Out, int32 Capacity) const
{
	if (!Host || !Api.CopyFfbTelemetry || !Out || Capacity <= 0) return 0;
	int32 Count = 0;
	const int32 Rc = Api.CopyFfbTelemetry(Host, Out, Capacity, &Count);
	if (Rc < 0)
	{
		UE_LOG(LogRacingHost, Error, TEXT("rg_host_copy_ffb_telemetry a echoue (%d) : %s"), Rc, *Api.GetLastError());
		return Rc;
	}
	return FMath::Clamp(Count, 0, Capacity);
}

int32 URacingHostSubsystem::CopyParticleSpawns(TArray<rg_particle_spawn>& Out) const
{
	Out.Reset();
	if (!Host || !Api.ParticleSpawns) return 0;
	Out.SetNumUninitialized(RG_PARTICLE_SPAWN_CAPACITY);
	const int32 Count = Api.ParticleSpawns(Host, Out.GetData(), Out.Num(), nullptr);
	if (Count < 0)
	{
		Out.Reset();
		UE_LOG(LogRacingHost, Error, TEXT("rg_host_particle_spawns a echoue (%d) : %s"), Count, *Api.GetLastError());
		return Count;
	}
	Out.SetNum(FMath::Min(Count, Out.Num()), EAllowShrinking::No);
	return Out.Num();
}

int32 URacingHostSubsystem::CopyBirds(TArray<rg_bird>& Out) const
{
	Out.Reset();
	if (!Host || !Api.Birds || !bHasView || View->bird_count == 0) return 0;
	Out.SetNumUninitialized(FMath::Min<int32>(static_cast<int32>(View->bird_count), RG_BIRD_CAPACITY));
	const int32 Count = Api.Birds(Host, Out.GetData(), Out.Num());
	if (Count < 0)
	{
		Out.Reset();
		UE_LOG(LogRacingHost, Error, TEXT("rg_host_birds a echoue (%d) : %s"), Count, *Api.GetLastError());
		return Count;
	}
	Out.SetNum(FMath::Min(Count, Out.Num()), EAllowShrinking::No);
	return Out.Num();
}

int32 URacingHostSubsystem::CopyParticleLooks(TArray<rg_particle_look>& Out) const
{
	Out.Reset();
	if (!Host || !Api.ParticleLooks) return 0;
	Out.SetNumZeroed(RG_PARTICLE_KIND_COUNT);
	const int32 Count = Api.ParticleLooks(Host, Out.GetData(), Out.Num());
	if (Count < 0)
	{
		Out.Reset();
		UE_LOG(LogRacingHost, Error, TEXT("rg_host_particle_looks a echoue (%d) : %s"), Count, *Api.GetLastError());
		return Count;
	}
	Out.SetNum(FMath::Min(Count, Out.Num()), EAllowShrinking::No);
	return Out.Num();
}

bool URacingHostSubsystem::SetTirePoints(int32 Wheel, TConstArrayView<rg_vec3> PointsAfd, rg_tire_geometry_view& OutGeometry) const
{
	OutGeometry = {};
	if (!Host || !Api.SetTirePoints) return false;
	const int32 Rc = Api.SetTirePoints(Host, Wheel, PointsAfd.GetData(), PointsAfd.Num(), &OutGeometry);
	if (Rc < 0)
	{
		UE_LOG(LogRacingHost, Error, TEXT("rg_host_set_tire_points a echoue (%d) : %s"), Rc, *Api.GetLastError());
		return false;
	}
	return true;
}

namespace
{
	/** Journalise un code de retour négatif de l'hôte ; vrai si l'appel a réussi. */
	bool CheckHostCall(const FRacingHostApi& Api, const TCHAR* Name, int32 Rc)
	{
		if (Rc < 0) UE_LOG(LogRacingHost, Error, TEXT("%s a echoue (%d) : %s"), Name, Rc, *Api.GetLastError());
		return Rc >= 0;
	}
}

bool URacingHostSubsystem::SetSimulatedConnected(const FString& Fixture, bool bConnected) const
{
	if (!Host || !Api.SetSimulatedConnected) return false;
	const FTCHARToUTF8 Name(*Fixture);
	return CheckHostCall(Api, TEXT("rg_host_set_simulated_connected"), Api.SetSimulatedConnected(Host, Name.Get(), bConnected ? 1 : 0));
}

bool URacingHostSubsystem::SetSimulatedAxis(const FString& Fixture, int32 Code, float Value) const
{
	if (!Host || !Api.SetSimulatedAxis) return false;
	const FTCHARToUTF8 Name(*Fixture);
	return CheckHostCall(Api, TEXT("rg_host_set_simulated_axis"), Api.SetSimulatedAxis(Host, Name.Get(), Code, Value));
}

bool URacingHostSubsystem::SetSimulatedButton(const FString& Fixture, int32 Code, bool bDown) const
{
	if (!Host || !Api.SetSimulatedButton) return false;
	const FTCHARToUTF8 Name(*Fixture);
	return CheckHostCall(Api, TEXT("rg_host_set_simulated_button"), Api.SetSimulatedButton(Host, Name.Get(), Code, bDown ? 1 : 0));
}

FString URacingHostSubsystem::AdjustCockpit(const FString& Action) const
{
	if (!Host || !Api.AdjustCockpit) return TEXT("hote absent");
	const FTCHARToUTF8 Name(*Action);
	char Refusal[512] = {};
	const int32 Rc = Api.AdjustCockpit(Host, Name.Get(), Refusal, sizeof Refusal);
	if (!CheckHostCall(Api, TEXT("rg_host_adjust_cockpit"), Rc)) return FString::Printf(TEXT("erreur (%d) : %s"), Rc, *Api.GetLastError());
	return FString(UTF8_TO_TCHAR(Refusal));
}

bool URacingHostSubsystem::AdjustSeat(const FString& Action) const
{
	if (!Host || !Api.AdjustSeat) return false;
	const FTCHARToUTF8 Name(*Action);
	return CheckHostCall(Api, TEXT("rg_host_adjust_seat"), Api.AdjustSeat(Host, Name.Get()));
}

FString URacingHostSubsystem::DuplicateProfile(const FString& Name) const
{
	if (!Host || !Api.DuplicateProfile) return TEXT("hote absent");
	const FTCHARToUTF8 Utf8(*Name);
	char Error[512] = {};
	const int32 Rc = Api.DuplicateProfile(Host, Utf8.Get(), Error, sizeof Error);
	if (!CheckHostCall(Api, TEXT("rg_host_duplicate_profile"), Rc)) return FString::Printf(TEXT("erreur (%d) : %s"), Rc, *Api.GetLastError());
	return FString(UTF8_TO_TCHAR(Error));
}

bool URacingHostSubsystem::ForceTireShape(int32 Wheel, float Radial, float Lateral, float Longitudinal, float InclinationRad, rg_tire_shape_view& Out) const
{
	Out = {};
	if (!Host || !Api.ForceTireShape) return false;
	return CheckHostCall(Api, TEXT("rg_host_force_tire_shape"), Api.ForceTireShape(Host, Wheel, Radial, Lateral, Longitudinal, InclinationRad, &Out));
}

bool URacingHostSubsystem::SettleSoftParts(const FVector3f& Force, float Seconds, rg_soft_parts_view& Out) const
{
	Out = {};
	if (!Host || !Api.SettleSoftParts) return false;
	const float Specific[3] = {Force.X, Force.Y, Force.Z};
	return CheckHostCall(Api, TEXT("rg_host_settle_soft_parts"), Api.SettleSoftParts(Host, Specific, Seconds, &Out));
}

bool URacingHostSubsystem::RehearseDashboard(const rg_dashboard_rehearsal& Command, rg_dashboard_screen_view& Out) const
{
	Out = {};
	if (!Host || !Api.RehearseDashboard) return false;
	return CheckHostCall(Api, TEXT("rg_host_rehearse_dashboard"), Api.RehearseDashboard(Host, &Command, &Out));
}

bool URacingHostSubsystem::RehearseWipers(const rg_wiper_rehearsal& Command, rg_wiper_rehearsal_view& Out) const
{
	Out = {};
	if (!Host || !Api.RehearseWipers) return false;
	return CheckHostCall(Api, TEXT("rg_host_rehearse_wipers"), Api.RehearseWipers(Host, &Command, &Out));
}

bool URacingHostSubsystem::PaintRubberFixture(rg_rubber_profile Profile, void* User, rg_rubber_fixture& Out) const
{
	Out = {};
	if (!Host || !Api.PaintRubberFixture) return false;
	const int32 Rc = Api.PaintRubberFixture(Host, Profile, User, &Out);
	return CheckHostCall(Api, TEXT("rg_host_paint_rubber_fixture"), Rc) && Rc == 1;
}

bool URacingHostSubsystem::PublishWaterFixture(rg_water_fixture& Out) const
{
	Out = {};
	if (!Host || !Api.PublishWaterFixture) return false;
	const int32 Rc = Api.PublishWaterFixture(Host, &Out);
	return CheckHostCall(Api, TEXT("rg_host_publish_water_fixture"), Rc) && Rc == 1;
}

bool URacingHostSubsystem::SetRainOverride(float Intensity01) const
{
	if (!Host || !Api.SetRainOverride) return false;
	return CheckHostCall(Api, TEXT("rg_host_set_rain_override"), Api.SetRainOverride(Host, Intensity01));
}

bool URacingHostSubsystem::PresentFree(const float CarPosition[3], const float CarRotation[4], double DeltaSeconds, rg_camera_view& Out) const
{
	Out = {};
	if (!Host || !Api.PresentFree) return false;
	return CheckHostCall(Api, TEXT("rg_host_present_free"), Api.PresentFree(Host, CarPosition, CarRotation, DeltaSeconds, &Out));
}

bool URacingHostSubsystem::GroundHeight(const float Position[3], float& OutHeight) const
{
	OutHeight = 0.f;
	if (!Host || !Api.GroundHeight) return false;
	const int32 Rc = Api.GroundHeight(Host, Position, &OutHeight);
	return CheckHostCall(Api, TEXT("rg_host_ground_height"), Rc);
}

bool URacingHostSubsystem::GrassChunk(int32 CellX, int32 CellZ, TArray<rg_grass_point_view>& Out) const
{
	if (!Host || !Api.GrassChunk) return false;
	const int32 Rc = Api.GrassChunk(Host, CellX, CellZ, Out.GetData(), Out.Num());
	if (Rc < 0) UE_LOG(LogRacingHost, Error, TEXT("rg_host_grass_chunk a echoue (%d) : %s"), Rc, *Api.GetLastError());
	return Rc == Out.Num();
}

bool URacingHostSubsystem::SetKeychainContacts(const float* BoxMin, const float* BoxMax, const float* GlassPoint, const float* GlassNormal, float LoopToCenterM) const
{
	if (!Host || !Api.SetKeychainContacts) return false;
	const int32 Rc = Api.SetKeychainContacts(Host, BoxMin, BoxMax, GlassPoint, GlassNormal, LoopToCenterM);
	if (Rc < 0)
	{
		UE_LOG(LogRacingHost, Error, TEXT("rg_host_set_keychain_contacts a echoue (%d) : %s"), Rc, *Api.GetLastError());
		return false;
	}
	return true;
}

bool URacingHostSubsystem::DescribeVehicle(const FString& VehicleId, RacingVehicleScene::FScene& Out)
{
	if (const RacingVehicleScene::FScene* Cached = VehicleScenes.Find(VehicleId))
	{
		Out = *Cached;
		return true;
	}
	FString Json;
	const FString ContentRoot = URacingHostSettings::ResolveProjectPath(GetDefault<URacingHostSettings>()->ContentRoot);
	if (!Api.DescribeVehicle(ContentRoot, VehicleId, Json) || !RacingVehicleScene::Parse(Json, Out))
	{
		UE_LOG(LogRacingHost, Warning, TEXT("Description du vehicule '%s' illisible ou sans dimensions"), *VehicleId);
		return false;
	}
	VehicleScenes.Add(VehicleId, Out);
	return true;
}

bool URacingHostSubsystem::DescribeNightLights(const FString& StageId, RacingStageScene::FNightLights& Out, RacingStageScene::FRenderLook* OutRender) const
{
	FString Json;
	const FString ContentRoot = URacingHostSettings::ResolveProjectPath(GetDefault<URacingHostSettings>()->ContentRoot);
	if (!Api.DescribeStage(ContentRoot, StageId, Json) || !RacingStageScene::ParseNightLights(Json, Out))
	{
		UE_LOG(LogRacingHost, Warning, TEXT("Description du circuit '%s' illisible : eclairage de nuit absent"), *StageId);
		return false;
	}
	if (OutRender) RacingStageScene::ParseRenderLook(Json, *OutRender);
	return true;
}

const rg_vehicle_visual_info* URacingHostSubsystem::GetVehicleVisual(int32 Vehicle) const
{
	if (!Host || !Api.VehicleVisual) return nullptr;
	const rg_vehicle_visual_info* Visual = nullptr;
	const int32 Rc = Api.VehicleVisual(Host, Vehicle, &Visual);
	if (Rc < 0)
	{
		static bool bErrorLogged = false;
		if (!bErrorLogged)
		{
			bErrorLogged = true;
			UE_LOG(LogRacingHost, Error, TEXT("rg_host_vehicle_visual (%d) a echoue (%d) : %s"), Vehicle, Rc, *Api.GetLastError());
		}
		return nullptr;
	}
	return Visual;
}

void URacingHostSubsystem::TakeDashboardEvents(TArray<FString>& OutMessages, int32& OutPageSteps)
{
	OutMessages = MoveTemp(PendingCockpitMessages);
	PendingCockpitMessages.Reset();
	OutPageSteps = PendingPageSteps;
	PendingPageSteps = 0;
}

void URacingHostSubsystem::TakeSkidPoints(TArray<rg_skid_point>& Out)
{
	Out = MoveTemp(PendingSkidPoints);
	PendingSkidPoints.Reset();
}

void URacingHostSubsystem::ApplyDisplaySettings()
{
	UGameUserSettings* User = GEngine ? GEngine->GetGameUserSettings() : nullptr;
	if (!Host || !bStarted || !User) return;
	const int32 Mode = Api.DisplayMode(Host);
	const int32 Quality = Api.RenderQuality(Host);
	if (Mode < 0 || Quality < 0)
	{
		UE_LOG(LogRacingHost, Warning, TEXT("Affichage de l'hote illisible : mode %d, qualite %d"), Mode, Quality);
		return;
	}
	User->SetFullscreenMode(Mode == RG_DISPLAY_FULLSCREEN ? EWindowMode::WindowedFullscreen : EWindowMode::Windowed);   // jamais Fullscreen
	User->SetOverallScalabilityLevel(FMath::Clamp(Quality, (int32)RG_QUALITY_LOW, (int32)RG_QUALITY_ULTRA));
	User->ApplySettings(false);
	const int32 Effects = Api.RenderEffects ? Api.RenderEffects(Host) : -1;
	if (Effects >= 0) RacingRender::SetEffects(Effects);
	else UE_LOG(LogRacingHost, Warning, TEXT("Effets graphiques de l'hote illisibles (%d) : tous actifs"), Effects);
	if (Api.RenderSetting)
		for (int32 Setting = 0; Setting <= RG_HOST_RENDER_SETTING_PARTICLE_SOFT_FADE; ++Setting)
			RacingRender::SetSetting(Setting, Api.RenderSetting(Host, Setting));
	// Rangs du plan 86, non contigus avec les précédents (contrat-reglages.md).
	if (Api.RenderSetting)
		for (const int32 Setting : { (int32)RG_HOST_RENDER_SETTING_UNREAL_SCANNED_SURFACES, (int32)RG_HOST_RENDER_SETTING_TRACKSIDE_SCATTER,
			(int32)RG_HOST_RENDER_SETTING_UNREAL_LEAF_TRANSMISSION, (int32)RG_HOST_RENDER_SETTING_GRASS_VARIATION,
			(int32)RG_HOST_RENDER_SETTING_HEADLIGHT_SHADOWS, (int32)RG_HOST_RENDER_SETTING_OPPONENT_LIGHTS, (int32)RG_HOST_RENDER_SETTING_TRACK_LIGHTS, (int32)RG_HOST_RENDER_SETTING_PERF_OVERLAY,
			(int32)RG_HOST_RENDER_SETTING_UNREAL_REFLEX, (int32)RG_HOST_RENDER_SETTING_UNREAL_DYNAMIC_RESOLUTION,
			(int32)RG_HOST_RENDER_SETTING_UNREAL_MEGA_LIGHTS, (int32)RG_HOST_RENDER_SETTING_UNREAL_HDR, (int32)RG_HOST_RENDER_SETTING_SKY_REALTIME })
			RacingRender::SetSetting(Setting, Api.RenderSetting(Host, Setting));
	if (Api.RenderSetting)
		for (int32 Setting = RG_HOST_RENDER_SETTING_UNREAL_VIEW_DISTANCE_QUALITY; Setting <= RG_HOST_RENDER_SETTING_UNREAL_MATERIAL_QUALITY; ++Setting)
			RacingRender::SetSetting(Setting, Api.RenderSetting(Host, Setting));
	if (Api.RenderSetting)
		for (int32 Setting = RG_HOST_RENDER_SETTING_UNREAL_MIRROR_REFRESH; Setting <= RG_HOST_RENDER_SETTING_UNREAL_MIRROR_VOLUMETRIC_FOG; ++Setting)
			RacingRender::SetSetting(Setting, Api.RenderSetting(Host, Setting));
	if (Api.RenderSetting)
		for (int32 Setting = RG_HOST_RENDER_SETTING_UNREAL_TREE_WIND_DISTANCE; Setting <= RG_HOST_RENDER_SETTING_UNREAL_INSTANCE_UPDATE; ++Setting)
			RacingRender::SetSetting(Setting, Api.RenderSetting(Host, Setting));
	// Valeurs décidées par l'hôte (rangs RESOLUTION_SCALE, FRAME_RATE_LIMIT, UNREAL_MIRROR_RESOLUTION, MIRROR_CONTENT à SUN_SHADOW_DISTANCE).
	if (Api.RenderSettingEffective)
	{
		for (const int32 Setting : { (int32)RG_HOST_RENDER_SETTING_RESOLUTION_SCALE, (int32)RG_HOST_RENDER_SETTING_FRAME_RATE_LIMIT, (int32)RG_HOST_RENDER_SETTING_UNREAL_MIRROR_RESOLUTION })
			RacingRender::SetDecided(Setting, Api.RenderSettingEffective(Host, Setting));
		for (int32 Setting = RG_HOST_RENDER_SETTING_MIRROR_CONTENT; Setting <= RG_HOST_RENDER_SETTING_SUN_SHADOW_DISTANCE; ++Setting)
			RacingRender::SetDecided(Setting, Api.RenderSettingEffective(Host, Setting));
	}
	else UE_LOG(LogRacingHost, Warning, TEXT("rg_host_render_setting_effective absent : valeurs decidees par l'hote indisponibles"));
	// Niveau du décor : l'hôte publie le choix fin, sinon la valeur du niveau ; -1 (Auto) laisse le préréglage de qualité du client.
	if (Api.RenderSettingEffective)
		for (const int32 Setting : { (int32)RG_HOST_RENDER_SETTING_VEGETATION_DISTANCE, (int32)RG_HOST_RENDER_SETTING_GRASS_DENSITY,
			(int32)RG_HOST_RENDER_SETTING_TRACKSIDE_SCATTER, (int32)RG_HOST_RENDER_SETTING_TRACKSIDE_DISTANCE,
			(int32)RG_HOST_RENDER_SETTING_TRACKSIDE_SHADOWS, (int32)RG_HOST_RENDER_SETTING_TRACKSIDE_FAR_LIMIT })
		{
			const int32 Published = Api.RenderSettingEffective(Host, Setting);
			if (Published >= 0) RacingRender::SetSetting(Setting, Published);
		}
	RacingRender::ApplyQuality(Quality, nullptr);
	UE_LOG(LogRacingHost, Log, TEXT("Affichage : mode %d, qualite %d, effets 0x%x"), Mode, Quality, RacingRender::EffectMask());
}

bool URacingHostSubsystem::RoadFrame(float StationM, FVector& OutCenterCm, FVector& OutForward) const
{
	if (!Host || !Api.RoadFrame) return false;
	rg_vec3 Center{}, Forward{};
	if (Api.RoadFrame(Host, StationM, &Center, &Forward) != 0) return false;
	OutCenterCm = FVector(Center.x, Center.y, Center.z);
	OutForward = FVector(Forward.x, Forward.y, Forward.z);
	return true;
}

void URacingHostSubsystem::NotifyKey(int32 KeyCode)
{
	if (Host && bStarted) Api.NotifyKey(Host, KeyCode);
}

void URacingHostSubsystem::NotifyPointer(int32 Kind, float X, float Y)
{
	if (Host && bStarted && Api.NotifyPointer) Api.NotifyPointer(Host, Kind, X, Y);
}

bool URacingHostSubsystem::SetFreeCameraOp(int32 Op, float A, float B)
{
	const float NoAxes[3] = {0.f, 0.f, 0.f};
	return Host && bStarted && Api.SetFreeCamera && Api.SetFreeCamera(Host, 0, NoAxes, 0, 0, Op, A, B) >= 0;
}

bool URacingHostSubsystem::IsFreeCameraDragging() const
{
	return Host && bStarted && Api.FreeCameraDragging && Api.FreeCameraDragging(Host) == 1;
}

bool URacingHostSubsystem::SendReplayCommand(int32 Kind, float Value)
{
	return Host && bStarted && Api.ReplayCommand && Api.ReplayCommand(Host, Kind, Value) >= 0;
}

bool URacingHostSubsystem::SendAction(int32 Action)
{
	if (!Host || !Api.SendAction) return false;
	const int32 Rc = Api.SendAction(Host, Action);
	if (Rc < 0) UE_LOG(LogRacingHost, Error, TEXT("rg_host_send_action (%d) a echoue (%d) : %s"), Action, Rc, *Api.GetLastError());
	return Rc >= 0;
}

bool URacingHostSubsystem::SetAnchors(const rg_camera_anchors& Anchors)
{
	if (!Host || !Api.SetAnchors) return false;
	const int32 Rc = Api.SetAnchors(Host, &Anchors);
	if (Rc < 0)
	{
		static bool bErrorLogged = false;
		if (!bErrorLogged)
		{
			bErrorLogged = true;
			UE_LOG(LogRacingHost, Error, TEXT("rg_host_set_anchors a echoue (%d) : %s"), Rc, *Api.GetLastError());
		}
		return false;
	}
	return true;
}

bool URacingHostSubsystem::SetViewer(const FVector& Position, const FVector& Forward, const FVector& Up)
{
	if (!Host || !Api.SetViewer) return false;
	const float P[3] = { float(Position.X), float(Position.Y), float(Position.Z) };
	const float F[3] = { float(Forward.X), float(Forward.Y), float(Forward.Z) };
	const float U[3] = { float(Up.X), float(Up.Y), float(Up.Z) };
	const int32 Rc = Api.SetViewer(Host, P, F, U);
	if (Rc < 0)
	{
		static bool bErrorLogged = false;
		if (!bErrorLogged)
		{
			bErrorLogged = true;
			UE_LOG(LogRacingHost, Error, TEXT("rg_host_set_viewer a echoue (%d) : %s"), Rc, *Api.GetLastError());
		}
		return false;
	}
	return true;
}

bool URacingHostSubsystem::SetBodyBounds(const rg_vec3& Min, const rg_vec3& Max)
{
	if (!Host || !Api.SetBodyBounds) return false;
	const float MinM[3] = { Min.x, Min.y, Min.z }, MaxM[3] = { Max.x, Max.y, Max.z };
	const int32 Rc = Api.SetBodyBounds(Host, MinM, MaxM);
	if (Rc < 0)
	{
		static bool bErrorLogged = false;
		if (!bErrorLogged)
		{
			bErrorLogged = true;
			UE_LOG(LogRacingHost, Error, TEXT("rg_host_set_body_bounds a echoue (%d) : %s"), Rc, *Api.GetLastError());
		}
		return false;
	}
	return true;
}

bool URacingHostSubsystem::SetWindscreen(const rg_windscreen_frame& Frame)
{
	if (!Host || !Api.SetWindscreen) return false;
	const int32 Rc = Api.SetWindscreen(Host, &Frame);
	if (Rc < 0)
	{
		static bool bErrorLogged = false;
		if (!bErrorLogged)
		{
			bErrorLogged = true;
			UE_LOG(LogRacingHost, Error, TEXT("rg_host_set_windscreen a echoue (%d) : %s"), Rc, *Api.GetLastError());
		}
		return false;
	}
	return true;
}

const rg_windscreen_water* URacingHostSubsystem::GetWindscreenWater()
{
	if (!Host || !bHasView || !Api.WindscreenWater) return nullptr;
	WindscreenWater = {};
	WindscreenWater.struct_size = sizeof(rg_windscreen_water);
	return Api.WindscreenWater(Host, &WindscreenWater) < 0 ? nullptr : &WindscreenWater;
}

FString URacingHostSubsystem::GetNotice() const
{
	return FPlatformTime::Seconds() < NoticeUntilSeconds ? Notice : FString();
}

FString URacingHostSubsystem::GetFaultDetail() const
{
	return FaultDetail;
}

void URacingHostSubsystem::SetFocused(bool bInFocus)
{
	bFocused = bInFocus;
	if (Host) Api.SetFocused(Host, bInFocus ? 1 : 0);
}

void URacingHostSubsystem::DestroyHost()
{
	if (!Host) return;
	rg_host* H = Host;
	Host = nullptr;
	bStarted = false;
	bHasView = false;
	PendingCockpitMessages.Reset();
	PendingPageSteps = 0;
	SessionInfo = nullptr;
	TracksideBindingTable.Reset();
	TracksideObjectPoses.Reset();
	PendingSkidPoints.Reset();
	Api.Destroy(H);
	FlushLog();
	UE_LOG(LogRacingHost, Log, TEXT("Hote detruit"));
}
