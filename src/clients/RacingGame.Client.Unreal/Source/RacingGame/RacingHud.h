#pragma once

#include "CoreMinimal.h"
#include "GameFramework/HUD.h"
#include "RacingHostApi.h"
#include "RacingHudTexts.h"
#include "RacingHud.generated.h"

/** Vitesse en km/h et tick physique de l'hôte (lus sur la voiture du joueur). */
UCLASS()
class RACINGGAME_API ARacingHud : public AHUD
{
	GENERATED_BODY()

public:
	virtual void DrawHUD() override;

	/** Commandes du rejeu : l'hôte décide ; le client les envoie (rg_host_replay_command). */
	void ReplayTogglePause();
	/** Règle la vitesse sur ReplaySpeeds[Index] par autant de pas de vitesse que nécessaire. */
	void ReplaySetSpeed(int32 Index);
	void ReplayRestart();

private:
	/** Textes composés du HUD, recomposés seulement quand la valeur affichée change. */
	FRacingHudTexts Texts;
	/** Échantillons FFB copiés une fois par image dans ce tableau préalloué (panneau visible seulement). */
	TArray<rg_ffb_sample> FfbSamples;
	/** Angle accumulé des roues (rad) pour les rayons des suspensions ; avance seulement quand le dessin est visible. */
	float SpinRadians[4] = {};
	/** Mode photo : dernier CaptureSerial vu, fin de l'affichage « Enregistré » (secondes plateforme). */
	bool bPhotoWasActive = false;
	uint32 PhotoSerial = 0;
	double PhotoSavedUntil = 0.0;
};
