#include "RacingHud.h"
#include "RacingCarPawn.h"
#include "Engine/Canvas.h"
#include "Engine/Engine.h"
#include "GameFramework/PlayerController.h"

void ARacingHud::DrawHUD()
{
	Super::DrawHUD();
	const ARacingCarPawn* Car = PlayerOwner ? Cast<ARacingCarPawn>(PlayerOwner->GetPawn()) : nullptr;
	if (!Car || !Canvas || !GEngine) return;
	const FString Text = FString::Printf(TEXT("%.0f km/h\ntick %lld"), Car->GetSpeedKmh(), Car->GetLastTick());
	DrawText(Text, FLinearColor::White, Canvas->SizeX * 0.04f, Canvas->SizeY * 0.88f, GEngine->GetLargeFont(), 2.0f);
}
