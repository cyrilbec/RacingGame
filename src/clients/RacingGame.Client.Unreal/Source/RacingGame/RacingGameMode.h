#pragma once

#include "CoreMinimal.h"
#include "GameFramework/GameModeBase.h"
#include "RacingGameMode.generated.h"

/** Crée et démarre l'hôte natif ; la voiture (ARacingCarPawn, pawn par défaut) le fait tourner à chaque image. */
UCLASS()
class RACINGGAME_API ARacingGameMode : public AGameModeBase
{
	GENERATED_BODY()

public:
	ARacingGameMode();

	virtual void StartPlay() override;
	virtual void EndPlay(const EEndPlayReason::Type EndPlayReason) override;
};
