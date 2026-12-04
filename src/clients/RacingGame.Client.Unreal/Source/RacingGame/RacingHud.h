#pragma once

#include "CoreMinimal.h"
#include "GameFramework/HUD.h"
#include "RacingHud.generated.h"

/** Vitesse en km/h et tick physique de l'hôte (lus sur la voiture du joueur). */
UCLASS()
class RACINGGAME_API ARacingHud : public AHUD
{
	GENERATED_BODY()

public:
	virtual void DrawHUD() override;
};
