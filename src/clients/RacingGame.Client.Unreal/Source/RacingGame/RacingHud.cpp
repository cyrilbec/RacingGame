#include "RacingHud.h"
#include "RacingCarPawn.h"
#include "Engine/Canvas.h"
#include "Engine/Engine.h"
#include "GameFramework/PlayerController.h"
#include "Engine/GameInstance.h"
#include "RacingHostSubsystem.h"
#include "RacingCapture.h"

void ARacingHud::DrawHUD()
{
	Super::DrawHUD();
	if (RacingCapture::IsRequested()) return;   // mode capture : rien dessiné
	if (Canvas && GEngine)
	{
		const UGameInstance* Instance = GetWorld() ? GetWorld()->GetGameInstance() : nullptr;
		const URacingHostSubsystem* Host = Instance ? Instance->GetSubsystem<URacingHostSubsystem>() : nullptr;
		if (Host && !Host->GetStatusMessage().IsEmpty())
		{
			DrawText(Host->GetStatusMessage(), FLinearColor::Yellow, Canvas->SizeX * 0.04f, Canvas->SizeY * 0.10f, GEngine->GetLargeFont(), 1.2f);
		}
		if (Host)
		{
			const FString Notice = Host->GetNotice();
			if (!Notice.IsEmpty())
			{
				DrawText(Notice, FLinearColor::White, Canvas->SizeX * 0.04f, Canvas->SizeY * 0.16f, GEngine->GetLargeFont(), 1.4f);
			}
			if (const rg_frame_view* View = Host->GetLastView())
			{
				FString Banner;
				if (View->pause_state == RG_PAUSE_PAUSED) Banner = TEXT("Pause — Échap : reprendre · Maj+Échap : quitter");
				else if (View->pause_state == RG_PAUSE_RESUMING) Banner = FString::FromInt(FMath::Max(1, FMath::CeilToInt(View->resume_countdown)));
				else if (View->pause_state == RG_PAUSE_IN_LAUNCHER) Banner = TEXT("Pause — réglages dans le launcher");
				if (!Banner.IsEmpty())
				{
					DrawText(Banner, FLinearColor::Yellow, Canvas->SizeX * 0.25f, Canvas->SizeY * 0.40f, GEngine->GetLargeFont(), 2.5f);
				}
			}
		}
	}
	const ARacingCarPawn* Car = PlayerOwner ? Cast<ARacingCarPawn>(PlayerOwner->GetPawn()) : nullptr;
	if (!Car || !Canvas || !GEngine) return;
	const FString Text = FString::Printf(TEXT("%.0f km/h\ntick %lld"), Car->GetSpeedKmh(), Car->GetLastTick());
	DrawText(Text, FLinearColor::White, Canvas->SizeX * 0.04f, Canvas->SizeY * 0.88f, GEngine->GetLargeFont(), 2.0f);
}
