#pragma once

#include "CoreMinimal.h"
#include "GameFramework/HUD.h"
#include "RacingHostApi.h"
#include "RacingHud.generated.h"

/** Vitesse en km/h et tick physique de l'hôte (lus sur la voiture du joueur). */
UCLASS()
class RACINGGAME_API ARacingHud : public AHUD
{
	GENERATED_BODY()

public:
	virtual void DrawHUD() override;

private:
	/** Échantillons FFB copiés une fois par image dans ce tableau préalloué (panneau visible seulement). */
	TArray<rg_ffb_sample> FfbSamples;
	/** Angle accumulé des roues (rad) pour les rayons des suspensions ; avance seulement quand le dessin est visible. */
	float SpinRadians[4] = {};
};
