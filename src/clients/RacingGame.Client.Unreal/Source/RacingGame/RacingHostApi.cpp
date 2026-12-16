#include "RacingGameStrict.h"
#include "RacingHostApi.h"
#include "RacingHostSettings.h"
#include "HAL/PlatformProcess.h"
#include "Misc/Paths.h"

bool FRacingHostApi::Load(const FString& DllPath)
{
	Unload();
	if (!FPaths::FileExists(DllPath))
	{
		UE_LOG(LogRacingHost, Error, TEXT("DLL de l'hote introuvable : %s"), *DllPath);
		return false;
	}

	// Les DLL FMOD voisines doivent etre trouvees : SetDllDirectory sur le dossier de la DLL.
	const FString Dir = FPaths::GetPath(DllPath);
	FPlatformProcess::PushDllDirectory(*Dir);
	Handle = FPlatformProcess::GetDllHandle(*DllPath);
	// Le DllImport « fmod » de l'hote est resolu plus tard, a la creation (apres PopDllDirectory) :
	// on precharge les DLL FMOD voisines pour que la resolution par nom les trouve deja chargees.
	if (Handle)
	{
		for (const TCHAR* Name : { TEXT("fmod.dll"), TEXT("fmodstudio.dll") })
		{
			const FString Path = FPaths::Combine(Dir, Name);
			if (FPaths::FileExists(Path))
			{
				if (void* Fmod = FPlatformProcess::GetDllHandle(*Path)) FmodHandles.Add(Fmod);
			}
		}
	}
	FPlatformProcess::PopDllDirectory(*Dir);
	if (!Handle)
	{
		UE_LOG(LogRacingHost, Error, TEXT("LoadLibrary a echoue : %s"), *DllPath);
		return false;
	}

	bool bOk = true;
	auto Resolve = [&](auto& Fn, const char* Name)
	{
		Fn = reinterpret_cast<std::remove_reference_t<decltype(Fn)>>(FPlatformProcess::GetDllExport(Handle, ANSI_TO_TCHAR(Name)));
		if (!Fn)
		{
			UE_LOG(LogRacingHost, Error, TEXT("Export absent : %hs (%s)"), Name, *DllPath);
			bOk = false;
		}
	};
	Resolve(ApiVersion, "rg_api_version");
	Resolve(FrameViewSize, "rg_frame_view_size");
	Resolve(Create, "rg_host_create");
	Resolve(Start, "rg_host_start");
	Resolve(Tick, "rg_host_tick");
	Resolve(NotifyKey, "rg_host_notify_key");
	Resolve(SetFocused, "rg_host_set_focused");
	Resolve(SendAction, "rg_host_send_action");
	Resolve(NextEvent, "rg_host_next_event");
	Resolve(SessionInfo, "rg_host_session_info");
	Resolve(Destroy, "rg_host_destroy");
	Resolve(LastError, "rg_last_error");
	Resolve(SessionResolve, "rg_session_resolve");
	Resolve(NotifyPointer, "rg_host_notify_pointer");
	Resolve(SetFreeCamera, "rg_host_set_free_camera");
	Resolve(FreeCameraDragging, "rg_host_free_camera_dragging");
	Resolve(ReplayCommand, "rg_host_replay_command");
	Resolve(RenderQuality, "rg_host_render_quality");
	Resolve(RenderEffects, "rg_host_render_effects");
	Resolve(RenderSetting, "rg_host_render_setting");
	Resolve(RenderSettingEffective, "rg_host_render_setting_effective");
	Resolve(DisplayMode, "rg_host_display_mode");
	Resolve(RoadFrame, "rg_host_road_frame");
	Resolve(RoadOverlay, "rg_host_road_overlay");
	Resolve(CopyRoadTexture, "rg_host_copy_road_texture");
	Resolve(SkidPoints, "rg_host_skid_points");
	Resolve(TracksideBindings, "rg_host_trackside_bindings");
	Resolve(TracksideObjects, "rg_host_trackside_objects");
	Resolve(VehicleVisual, "rg_host_vehicle_visual");
	Resolve(SetAnchors, "rg_host_set_anchors");
	Resolve(SetViewer, "rg_host_set_viewer");
	Resolve(SetBodyBounds, "rg_host_set_body_bounds");
	Resolve(SetWiperGeometry, "rg_host_set_wiper_geometry");
	Resolve(SetWindscreen, "rg_host_set_windscreen");
	Resolve(WindscreenWater, "rg_host_windscreen_water");
	Resolve(CopyFfbTelemetry, "rg_host_copy_ffb_telemetry");
	Resolve(SetTirePoints, "rg_host_set_tire_points");
	Resolve(GrassChunk, "rg_host_grass_chunk");
	Resolve(ParticleSpawns, "rg_host_particle_spawns");
	Resolve(ParticleLooks, "rg_host_particle_looks");
	Resolve(Birds, "rg_host_birds");
	Resolve(SetSimulatedConnected, "rg_host_set_simulated_connected");
	Resolve(SetSimulatedAxis, "rg_host_set_simulated_axis");
	Resolve(SetSimulatedButton, "rg_host_set_simulated_button");
	Resolve(AdjustCockpit, "rg_host_adjust_cockpit");
	Resolve(AdjustSeat, "rg_host_adjust_seat");
	Resolve(DuplicateProfile, "rg_host_duplicate_profile");
	Resolve(ForceTireShape, "rg_host_force_tire_shape");
	Resolve(SettleSoftParts, "rg_host_settle_soft_parts");
	Resolve(RehearseDashboard, "rg_host_rehearse_dashboard");
	Resolve(RehearseWipers, "rg_host_rehearse_wipers");
	Resolve(PaintRubberFixture, "rg_host_paint_rubber_fixture");
	Resolve(PublishWaterFixture, "rg_host_publish_water_fixture");
	Resolve(SetRainOverride, "rg_host_set_rain_override");
	Resolve(PresentFree, "rg_host_present_free");
	Resolve(GroundHeight, "rg_host_ground_height");
	Resolve(SetKeychainContacts, "rg_host_set_keychain_contacts");
	Resolve(ContentDescribeVehicle, "rg_content_describe_vehicle");
	Resolve(ContentDescribeStage, "rg_content_describe_stage");
	Resolve(ContentFree, "rg_content_free");
	if (bOk && (ApiVersion() != RG_API_VERSION || FrameViewSize() != static_cast<int32>(sizeof(rg_frame_view))))
	{
		UE_LOG(LogRacingHost, Error, TEXT("Version ou taille incompatible : api %d (attendu %d), frame_view %d (attendu %d) : %s"),
			ApiVersion(), RG_API_VERSION, FrameViewSize(), static_cast<int32>(sizeof(rg_frame_view)), *DllPath);
		bOk = false;
	}
	if (!bOk)
	{
		Unload();
	}
	return bOk;
}

void FRacingHostApi::Unload()
{
	for (void* Fmod : FmodHandles) FPlatformProcess::FreeDllHandle(Fmod);
	FmodHandles.Reset();
	if (Handle)
	{
		FPlatformProcess::FreeDllHandle(Handle);
		Handle = nullptr;
	}
	ApiVersion = nullptr; FrameViewSize = nullptr; Create = nullptr; Start = nullptr; Tick = nullptr;
	NotifyKey = nullptr; SetFocused = nullptr; SendAction = nullptr; NextEvent = nullptr;
	SessionInfo = nullptr; Destroy = nullptr; LastError = nullptr;
	SessionResolve = nullptr; NotifyPointer = nullptr; SetFreeCamera = nullptr; FreeCameraDragging = nullptr; ReplayCommand = nullptr; RenderQuality = nullptr; RenderEffects = nullptr; RenderSetting = nullptr; RenderSettingEffective = nullptr; DisplayMode = nullptr; RoadFrame = nullptr;
	RoadOverlay = nullptr; CopyRoadTexture = nullptr; SkidPoints = nullptr; TracksideBindings = nullptr; TracksideObjects = nullptr; VehicleVisual = nullptr; SetAnchors = nullptr; SetViewer = nullptr; SetWiperGeometry = nullptr;
	SetWindscreen = nullptr; WindscreenWater = nullptr; SetBodyBounds = nullptr; ContentDescribeVehicle = nullptr; ContentDescribeStage = nullptr; ContentFree = nullptr;
		CopyFfbTelemetry = nullptr; SetTirePoints = nullptr; SetKeychainContacts = nullptr; GrassChunk = nullptr;
	ParticleSpawns = nullptr; ParticleLooks = nullptr; Birds = nullptr;
	SetSimulatedConnected = nullptr; SetSimulatedAxis = nullptr; SetSimulatedButton = nullptr; AdjustCockpit = nullptr; AdjustSeat = nullptr;
	DuplicateProfile = nullptr; ForceTireShape = nullptr; SettleSoftParts = nullptr; RehearseDashboard = nullptr; RehearseWipers = nullptr;
	PaintRubberFixture = nullptr; PublishWaterFixture = nullptr; SetRainOverride = nullptr; PresentFree = nullptr; GroundHeight = nullptr;
}

bool FRacingHostApi::DescribeVehicle(const FString& ContentDir, const FString& VehicleId, FString& OutJson) const
{
	if (!ContentDescribeVehicle || !ContentFree) return false;
	rg_blob Blob = {};
	const FTCHARToUTF8 Dir(*ContentDir), Id(*VehicleId);
	const int32 Rc = ContentDescribeVehicle(Dir.Get(), Id.Get(), &Blob);
	if (Rc < 0)
	{
		UE_LOG(LogRacingHost, Error, TEXT("rg_content_describe_vehicle(%s) a echoue (%d) : %s"), *VehicleId, Rc, *GetLastError());
		return false;
	}
	OutJson = FString(FUTF8ToTCHAR(reinterpret_cast<const ANSICHAR*>(Blob.data), Blob.length));
	ContentFree(&Blob);
	return true;
}

bool FRacingHostApi::DescribeStage(const FString& ContentDir, const FString& StageId, FString& OutJson) const
{
	if (!ContentDescribeStage || !ContentFree) return false;
	rg_blob Blob = {};
	const FTCHARToUTF8 Dir(*ContentDir), Id(*StageId);
	const int32 Rc = ContentDescribeStage(Dir.Get(), Id.Get(), &Blob);
	if (Rc < 0)
	{
		UE_LOG(LogRacingHost, Error, TEXT("rg_content_describe_stage(%s) a echoue (%d) : %s"), *StageId, Rc, *GetLastError());
		return false;
	}
	OutJson = FString(FUTF8ToTCHAR(reinterpret_cast<const ANSICHAR*>(Blob.data), Blob.length));
	ContentFree(&Blob);
	return true;
}

FString FRacingHostApi::GetLastError() const
{
	if (!LastError) return FString();
	char Buffer[1024] = {};
	LastError(Buffer, sizeof Buffer);
	return FString(UTF8_TO_TCHAR(Buffer));
}
