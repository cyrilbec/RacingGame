#include "RacingGameMode.h"
#include "RacingHostSubsystem.h"
#include "RacingHostSettings.h"
#include "RacingCarPawn.h"
#include "RacingHud.h"
#include "Engine/Engine.h"
#include "Engine/GameInstance.h"
#include "Engine/GameViewportClient.h"
#include "GenericPlatform/GenericWindow.h"
#include "Misc/App.h"
#include "Framework/Application/SlateApplication.h"
#include "Widgets/SWindow.h"

namespace
{
	URacingHostSubsystem* GetHost(const UObject* Context)
	{
		const UWorld* World = Context ? Context->GetWorld() : nullptr;
		UGameInstance* Instance = World ? World->GetGameInstance() : nullptr;
		return Instance ? Instance->GetSubsystem<URacingHostSubsystem>() : nullptr;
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
}

ARacingGameMode::ARacingGameMode()
{
	// La voiture tique l'hote (RacingCarPawn::Tick) ; le mode de jeu ne fait que le creer et le detruire.
	DefaultPawnClass = ARacingCarPawn::StaticClass();
	HUDClass = ARacingHud::StaticClass();
}

void ARacingGameMode::StartPlay()
{
	if (URacingHostSubsystem* Host = GetHost(this))
	{
		const bool bAudio = FApp::CanEverRender();
		if (Host->CreateHost(FindGameWindowHandle(), bAudio))
		{
			Host->StartHost();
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
