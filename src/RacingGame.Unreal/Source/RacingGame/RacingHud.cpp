#include "RacingHud.h"
#include "RacingCarPawn.h"
#include "Engine/Canvas.h"
#include "Engine/Engine.h"
#include "GameFramework/PlayerController.h"
#include "Engine/GameInstance.h"
#include "RacingHostSubsystem.h"

void ARacingHud::DrawHUD()
{
	Super::DrawHUD();
	if (Canvas && GEngine)
	{
		const UGameInstance* Instance = GetWorld() ? GetWorld()->GetGameInstance() : nullptr;
		const URacingHostSubsystem* Host = Instance ? Instance->GetSubsystem<URacingHostSubsystem>() : nullptr;
		if (Host && !Host->GetStatusMessage().IsEmpty())
		{
			DrawText(Host->GetStatusMessage(), FLinearColor::Yellow, Canvas->SizeX * 0.04f, Canvas->SizeY * 0.10f, GEngine->GetLargeFont(), 1.2f);
		}
	}
	const ARacingCarPawn* Car = PlayerOwner ? Cast<ARacingCarPawn>(PlayerOwner->GetPawn()) : nullptr;
	if (!Car || !Canvas || !GEngine) return;
	const FString Text = FString::Printf(TEXT("%.0f km/h\ntick %lld"), Car->GetSpeedKmh(), Car->GetLastTick());
	DrawText(Text, FLinearColor::White, Canvas->SizeX * 0.04f, Canvas->SizeY * 0.88f, GEngine->GetLargeFont(), 2.0f);
}
