#include "RacingHostSubsystem.h"
#include "RacingHostSettings.h"
#include "RacingKeyboard.h"
#include "Misc/Paths.h"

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

	const FTCHARToUTF8 Content(*URacingHostSettings::ResolveProjectPath(Settings->ContentRoot));
	const FTCHARToUTF8 UserData(*URacingHostSettings::ResolveProjectPath(Settings->UserDataDir));
	const FTCHARToUTF8 Vehicle(*Settings->VehicleId);
	const FTCHARToUTF8 Stage(*Settings->StageId);

	rg_host_options Options = {};
	Options.struct_size = sizeof(Options);
	Options.content_root = Content.Get();
	Options.user_data_dir = UserData.Get();   // jamais NULL : NULL = dossier de Godot (reglages partages)
	Options.vehicle_id = Vehicle.Get();
	Options.stage_id = Stage.Get();
	Options.window_handle = Hwnd;
	Options.engine = 1;
	Options.audio = bAudio ? 1 : 0;
	Options.focused = 1;
	Options.is_key_down = &URacingHostSubsystem::HostIsKeyDown;   // lit le clavier seulement si la fenetre a le focus
	Options.log = &URacingHostSubsystem::HostLog;
	Options.user = this;

	const int32 Rc = Api.Create(&Options, &Host);
	FlushLog();
	if (Rc < 0)
	{
		UE_LOG(LogRacingHost, Error, TEXT("rg_host_create a echoue (%d) : %s"), Rc, *Api.GetLastError());
		Host = nullptr;
		return false;
	}
	bKeyboardEnabled = Hwnd != nullptr;   // -nullrhi et tests : aucune entree
	bFocused = true;
	View = MakeUnique<rg_frame_view>();
	FMemory::Memzero(*View);
	UE_LOG(LogRacingHost, Log, TEXT("Hote cree (vehicule %s, piste %s, audio %d, hwnd %s)"),
		*Settings->VehicleId, *Settings->StageId, Options.audio, Hwnd ? TEXT("oui") : TEXT("non"));
	return true;
}

bool URacingHostSubsystem::StartHost()
{
	if (!Host || bStarted) return false;
	const int32 Rc = Api.Start(Host);
	FlushLog();
	if (Rc < 0)
	{
		UE_LOG(LogRacingHost, Error, TEXT("rg_host_start a echoue (%d) : %s"), Rc, *Api.GetLastError());
		return false;
	}
	bStarted = true;
	Api.SessionInfo(Host, &SessionInfo);
	UE_LOG(LogRacingHost, Log, TEXT("Hote demarre"));
	return true;
}

const rg_frame_view* URacingHostSubsystem::TickHost(float Dt)
{
	if (!Host || !bStarted) return nullptr;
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
		UE_LOG(LogRacingHost, Log, TEXT("Evenement hote : kind=%d action=%d value=%f"), (int32)Event.kind, (int32)Event.action, (double)Event.value);
	}
	FlushLog();
	return View.Get();
}

void URacingHostSubsystem::NotifyKey(int32 KeyCode)
{
	if (Host && bStarted) Api.NotifyKey(Host, KeyCode);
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
	SessionInfo = nullptr;
	Api.Destroy(H);
	FlushLog();
	UE_LOG(LogRacingHost, Log, TEXT("Hote detruit"));
}
