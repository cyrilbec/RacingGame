#include "RacingGameStrict.h"
#include "RacingGameMode.h"
#include "RacingHostSubsystem.h"
#include "RacingHostSettings.h"
#include "RacingCarPawn.h"
#include "RacingCarModel.h"
#include "RacingOpponentPawn.h"
#include "RacingHud.h"
#include "RacingRender.h"
#include "RacingEnvironment.h"
#include "RacingRoadSurface.h"
#include "RacingSkidMarks.h"
#include "RacingScatter.h"
#include "RacingCapture.h"
#include "RacingParticleTest.h"
#include "RacingReplayRenderer.h"
#include "RacingRain.h"
#include "RacingSpray.h"
#include "RacingTireEmissions.h"
#include "Engine/Engine.h"
#include "Engine/GameInstance.h"
#include "Engine/GameViewportClient.h"
#include "GenericPlatform/GenericWindow.h"
#include "Misc/App.h"
#include "Framework/Application/SlateApplication.h"
#include "Widgets/SWindow.h"
#include "Kismet/GameplayStatics.h"
#include "Misc/PackageName.h"
#include "Misc/Paths.h"

namespace
{
	URacingHostSubsystem* GetHost(const UObject* Context)
	{
		const UWorld* World = Context ? Context->GetWorld() : nullptr;
		UGameInstance* Instance = World ? World->GetGameInstance() : nullptr;
		return Instance ? Instance->GetSubsystem<URacingHostSubsystem>() : nullptr;
	}

	/** Premier mot de l'identifiant du circuit, initiale en capitale (règle de tools/unreal/import_content.py). */
	FString MapNameForStage(const FString& StageId)
	{
		FString Word, Rest;
		if (!StageId.Split(TEXT("_"), &Word, &Rest)) Word = StageId;
		return Word.Len() > 0 ? Word.Left(1).ToUpper() + Word.Mid(1).ToLower() : Word;
	}

	void* FindViewportWindowHandle()
	{
		if (GEngine && GEngine->GameViewport)
		{
			const TSharedPtr<SWindow> Window = GEngine->GameViewport->GetWindow();
			if (Window.IsValid())
			{
				const TSharedPtr<FGenericWindow> Native = Window->GetNativeWindow();
				if (Native.IsValid()) return Native->GetOSWindowHandle();
			}
		}
		return nullptr;
	}

	void* FindGameWindowHandle()
	{
		if (void* Hwnd = FindViewportWindowHandle()) return Hwnd;
		if (FSlateApplication::IsInitialized())
		{
			// La fenetre du viewport peut ne pas etre rattachee a StartPlay : repli sur la fenetre de premier niveau.
			TSharedPtr<SWindow> Window = FSlateApplication::Get().GetActiveTopLevelWindow();
			if (!Window.IsValid())
			{
				const TArray<TSharedRef<SWindow>> Windows = FSlateApplication::Get().GetTopLevelWindows();
				if (Windows.Num() > 0) Window = Windows[0];
			}
			if (Window.IsValid() && Window->GetNativeWindow().IsValid()) return Window->GetNativeWindow()->GetOSWindowHandle();
		}
		return nullptr;   // -nullrhi : pas de fenetre, pas de peripherique exclusif
	}

	/** Un pawn par adversaire de la session ; un modele non importe est signale a l'ecran sans arreter la partie. */
	void SpawnOpponents(UWorld& World, URacingHostSubsystem& Host)
	{
		const rg_session_info* Session = Host.GetSessionInfo();
		if (!Session || !Session->opponents) return;
		TArray<FString> Missing;
		for (int32 i = 0; i < Session->opponent_count; ++i)
		{
			const FString Id = UTF8_TO_TCHAR(Session->opponents[i].id ? Session->opponents[i].id : "");
			if (!FPaths::FileExists(RacingCarModel::NodesPath(Id))) { Missing.AddUnique(Id); continue; }
			ARacingOpponentPawn* Opponent = World.SpawnActor<ARacingOpponentPawn>();
			if (Opponent && !Opponent->Build(Host, i)) Opponent->Destroy();
		}
		if (Missing.Num() > 0)
		{
			const FString Message = FString::Printf(TEXT("Adversaire non importé : %s — tools/unreal/prepare.ps1"), *FString::Join(Missing, TEXT(", ")));
			UE_LOG(LogRacingHost, Warning, TEXT("RG_OPPONENT %s"), *Message);
			Host.SetStatusMessage(Message);
		}
	}
}

ARacingGameMode::ARacingGameMode()
{
	// La voiture tique l'hote (RacingCarPawn::Tick) ; le mode de jeu ne fait que le creer et le detruire.
	DefaultPawnClass = ARacingCarPawn::StaticClass();
	HUDClass = ARacingHud::StaticClass();
}

void ARacingGameMode::StartPlay()
{
	FString CapturePath;
	const bool bCapture = RacingCapture::IsRequested(&CapturePath);
	FString RenderPath;
	const bool bRender = RacingReplayRender::IsRequested(&RenderPath);
	bool bHostForRender = false, bLevelChange = false;
	if (FApp::CanEverRender()) RacingRender::LogState();
	URacingHostSubsystem* HostForCapture = nullptr;
	if (URacingHostSubsystem* Host = GetHost(this))
	{
		Host->SetStatusMessage(FString());
		FString VehicleId, StageId;
		if (Host->ResolveSession(VehicleId, StageId))
		{
			const FString MapName = MapNameForStage(StageId);
			const FString MapPath = FString::Printf(TEXT("/Game/Maps/%s"), *MapName);
			const FString NodesPath = RacingCarModel::NodesPath(VehicleId);
			if (!FPackageName::DoesPackageExist(MapPath))
			{
				Host->SetStatusMessage(FString::Printf(TEXT("Contenu non importé : %s — tools/unreal/import-content.ps1 -Stage %s -Vehicle %s"), *StageId, *StageId, *VehicleId));
			}
			else if (!FPaths::FileExists(NodesPath))
			{
				Host->SetStatusMessage(FString::Printf(TEXT("Contenu non importé : %s — tools/unreal/import-content.ps1 -Stage %s -Vehicle %s"), *VehicleId, *StageId, *VehicleId));
			}
			else if (!UGameplayStatics::GetCurrentLevelName(this, true).Equals(MapName, ESearchCase::IgnoreCase))
			{
				// Autre carte que celle ouverte : l'hôte se crée au StartPlay suivant.
				bLevelChange = true;
				UGameplayStatics::OpenLevel(this, FName(*MapPath));
			}
			else if (bCapture)
			{
				// Mode capture : ni fenetre exclusive ni audio, pas de reglages d'affichage de l'hote.
				if (Host->CreateHost(nullptr, false) && Host->StartHost()) HostForCapture = Host;
			}
			else if (bRender)
			{
				// Rendu hors ligne : ni fenetre exclusive ni audio, comme la capture.
				bHostForRender = Host->CreateHost(nullptr, false) && Host->StartHost();
			}
			else if (Host->CreateHost(FindGameWindowHandle(), FApp::CanEverRender()) && Host->StartHost() && FApp::CanEverRender())
			{
				Host->ApplyDisplaySettings();
			}
		}
	}
	if (UWorld* World = GetWorld())
	{
		ARacingEnvironment* Env = World->SpawnActor<ARacingEnvironment>();
		const URacingHostSubsystem* StartedHost = GetHost(this);
		if (StartedHost && StartedHost->IsStarted())
		{
			World->SpawnActor<ARacingRoadSurface>();
			World->SpawnActor<ARacingSkidMarks>();
			World->SpawnActor<ARacingScatter>();
			if (ARacingRain* RainActor = World->SpawnActor<ARacingRain>()) RainActor->SetEnvironment(Env);
			World->SpawnActor<ARacingSpray>();
			World->SpawnActor<ARacingTireEmissions>();
			if (URacingHostSubsystem* OpponentHost = GetHost(this)) SpawnOpponents(*World, *OpponentHost);
		}
		if (ARacingParticleTest::IsRequested()) World->SpawnActor<ARacingParticleTest>();
		if (bRender && !bLevelChange)
		{
			ARacingReplayRenderer* Renderer = bHostForRender ? World->SpawnActor<ARacingReplayRenderer>() : nullptr;
			if (Renderer) Renderer->SetEnvironment(Env);
			if (!Renderer || !Renderer->LoadTask(RenderPath))
			{
				UE_LOG(LogRacingRender, Error, TEXT("RG_REPLAYRENDER rendu impossible (contenu, session ou tache) : voir le journal"));
				FPlatformMisc::RequestExitWithStatus(false, 1);
			}
		}
		if (HostForCapture)
		{
			ARacingCaptureDirector* Director = World->SpawnActor<ARacingCaptureDirector>();
			if (Director)
			{
				Director->SetEnvironment(Env);
				if (!Director->LoadTask(CapturePath)) FPlatformMisc::RequestExitWithStatus(false, 1);
			}
		}
	}
	Super::StartPlay();
}

void ARacingGameMode::EndPlay(const EEndPlayReason::Type EndPlayReason)
{
	if (URacingHostSubsystem* Host = GetHost(this))
	{
		Host->DestroyHost();
	}
	Super::EndPlay(EndPlayReason);
}
