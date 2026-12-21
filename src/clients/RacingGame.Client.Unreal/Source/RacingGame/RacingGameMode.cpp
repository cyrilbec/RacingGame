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
#include "RacingTracksideMotion.h"
#include "RacingLoadingScreen.h"
#include "Engine/AssetManager.h"
#include "Engine/StreamableManager.h"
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
		if (!Session) return;
		// Fantôme du meilleur tour : seulement sans adversaire (contre-la-montre) ; reste masqué tant que l'hôte ne publie pas de pose.
		if (Session->opponent_count == 0 && Session->vehicle.id)
		{
			const FString PlayerId = UTF8_TO_TCHAR(Session->vehicle.id);
			if (FPaths::FileExists(RacingCarModel::NodesPath(PlayerId)))
				if (ARacingOpponentPawn* Ghost = World.SpawnActor<ARacingOpponentPawn>(); Ghost && !Ghost->BuildGhost(Host)) Ghost->Destroy();
		}
		if (!Session->opponents) return;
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
	// Comme Godot (sans fenêtre ou sous un script d'outil : d'un bloc) : la partie est alors prête au retour.
	const bool bScreen = FApp::CanEverRender() && !FApp::IsUnattended() && !GIsAutomationTesting && !bCapture && !bRender
		&& GEngine && GEngine->GameViewport;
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
				if (bScreen)
				{
					// L'écran doit être dessiné avant le changement de carte, qui bloque.
					Screen = MakeShared<FRacingLoadingScreen>();
					Steps.Add({ TEXT("Chargement du circuit…"), 0.f, [this, MapPath]() { UGameplayStatics::OpenLevel(this, FName(*MapPath)); return true; } });
				}
				else
				{
					UGameplayStatics::OpenLevel(this, FName(*MapPath));
				}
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
			else
			{
				if (bScreen)
				{
					LoadBehindScreen();
				}
				else
				{
					CreateSessionHost(*Host);
					if (Host->StartHost() && FApp::CanEverRender()) Host->ApplyDisplaySettings();
				}
			}
		}
	}
	if (Screen)
	{
		Screen->Show();
		// Au changement de carte, la carte quittée démarre tout de suite, comme sans écran.
		if (bLevelChange) FinishStartPlay(bRender, RenderPath, bHostForRender, bLevelChange, HostForCapture, CapturePath);
		LoadingTicker = FTSTicker::GetCoreTicker().AddTicker(FTickerDelegate::CreateUObject(this, &ARacingGameMode::TickLoading));
		return;
	}
	FinishStartPlay(bRender, RenderPath, bHostForRender, bLevelChange, HostForCapture, CapturePath);
}

void ARacingGameMode::CreateSessionHost(URacingHostSubsystem& Host)
{
	Host.CreateHost(FindGameWindowHandle(), FApp::CanEverRender());
}

void ARacingGameMode::LoadBehindScreen()
{
	Screen = MakeShared<FRacingLoadingScreen>();
	const auto PlayerVehicle = [this]()
	{
		TArray<FString> Ids;
		FString VehicleId, StageId;
		URacingHostSubsystem* Host = GetHost(this);
		if (Host && Host->ResolveSession(VehicleId, StageId)) Ids.Add(VehicleId);
		return Ids;
	};
	const auto Opponents = [this]()
	{
		TArray<FString> Ids;
		const URacingHostSubsystem* Host = GetHost(this);
		const rg_session_info* Session = Host ? Host->GetSessionInfo() : nullptr;
		for (int32 i = 0; Session && Session->opponents && i < Session->opponent_count; ++i)
			Ids.AddUnique(UTF8_TO_TCHAR(Session->opponents[i].id ? Session->opponents[i].id : ""));
		return Ids;
	};

	// Maillages du joueur lus avant StartHost, qui y prend la géométrie des balais.
	Steps.Add({ TEXT("Chargement des voitures…"), 0.05f, PreloadVehicles(PlayerVehicle, 0.05f, 0.55f) });
	Steps.Add({ TEXT("Préparation de la session…"), 0.55f, [this]()
	{
		if (URacingHostSubsystem* Host = GetHost(this))
		{
			CreateSessionHost(*Host);
			if (Host->StartHost()) Host->ApplyDisplaySettings();
		}
		return true;
	} });
	Steps.Add({ TEXT("Chargement des voitures…"), 0.65f, PreloadVehicles(Opponents, 0.65f, 0.8f) });
	Steps.Add({ TEXT("Habillage du circuit…"), 0.8f, [this]()
	{
		FinishStartPlay(false, FString(), false, false, nullptr, FString());
		return true;
	} });
	// Les premières images (shaders, textures) restent cachées par l'écran.
	Steps.Add({ TEXT("Mise en piste…"), 1.f, [Frames = 10]() mutable { return --Frames <= 0; } });
}

TFunction<bool()> ARacingGameMode::PreloadVehicles(TFunction<TArray<FString>()> VehicleIds, float From, float To)
{
	TSharedPtr<FStreamableHandle> Handle;
	bool bRequested = false;
	return [this, VehicleIds = MoveTemp(VehicleIds), From, To, Handle, bRequested]() mutable
	{
		if (!bRequested)
		{
			bRequested = true;
			TArray<FSoftObjectPath> Paths;
			for (const FString& VehicleId : VehicleIds())
			{
				// Un modèle non importé est signalé plus loin par le chargeur concerné.
				if (!FPaths::FileExists(RacingCarModel::NodesPath(VehicleId))) continue;
				RacingCarModel::FNodeMap Nodes;
				TArray<FString> Order;
				if (!RacingCarModel::LoadNodes(VehicleId, Nodes, Order)) continue;
				for (const auto& Node : Nodes)
					if (!Node.second.MeshPath.IsEmpty()) Paths.AddUnique(FSoftObjectPath(Node.second.MeshPath));
			}
			if (Paths.Num() > 0) Handle = UAssetManager::GetStreamableManager().RequestAsyncLoad(MoveTemp(Paths));
			if (Handle.IsValid()) Preloads.Add(Handle);
		}
		if (!Handle.IsValid() || Handle->HasLoadCompleted() || Handle->WasCanceled()) return true;
		Screen->Advance(FMath::Lerp(From, To, Handle->GetProgress()));
		return false;
	};
}

bool ARacingGameMode::TickLoading(float DeltaSeconds)
{
	if (FramesToWait > 0)
	{
		--FramesToWait;
		return true;
	}
	if (Steps.Num() == 0)
	{
		StopLoading();
		return false;
	}
	if (!bStepShown)
	{
		// Le travail peut bloquer : on rend la main le temps que le libellé soit dessiné.
		bStepShown = true;
		Screen->SetLabel(Steps[0].Label);
		Screen->Advance(Steps[0].Fraction);
		FramesToWait = 2;
		return true;
	}
	if (Steps[0].Work())
	{
		// Un EndPlay pendant le travail a pu tout vider.
		if (Steps.Num() > 0) Steps.RemoveAt(0);
		bStepShown = false;
	}
	return true;
}

void ARacingGameMode::StopLoading()
{
	if (LoadingTicker.IsValid()) FTSTicker::GetCoreTicker().RemoveTicker(LoadingTicker);
	LoadingTicker.Reset();
	Steps.Reset();
	Preloads.Reset();
	Screen.Reset();
}

void ARacingGameMode::FinishStartPlay(bool bRender, const FString& RenderPath, bool bHostForRender, bool bLevelChange, URacingHostSubsystem* HostForCapture, const FString& CapturePath)
{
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
			World->SpawnActor<ARacingTracksideMotion>();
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
	StopLoading();
	if (URacingHostSubsystem* Host = GetHost(this))
	{
		Host->DestroyHost();
	}
	Super::EndPlay(EndPlayReason);
}

void ARacingGameMode::BeginDestroy()
{
	// Fermeture pendant le chargement : sans BeginPlay, EndPlay n'est pas appelé.
	StopLoading();
	Super::BeginDestroy();
}
