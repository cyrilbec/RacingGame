#pragma once

#include "CoreMinimal.h"
#include "rg_host.h"

class URacingHostSubsystem;
struct rg_frame_view;
class UTexture2D;

namespace RacingRoad
{
	// RGB8 -> B8G8R8A8 : B = rgb[2], G = rgb[1], R = rgb[0], A = 255.
	void RgbToBgra(const uint8* Rgb, int32 Pixels, uint8* Bgra);
}

/** Textures de gomme et d'eau de la route (contrat-route.md, « Textures »). Une révision n'est envoyée qu'au plus toutes les 0,25 s. */
class FRacingRoadTextures
{
public:
	// Appelé à chaque image après TickHost ; envoie une texture quand sa révision change et qu'au moins 0,25 s (temps réel) a passé depuis son dernier envoi.
	void Update(const URacingHostSubsystem& Host, const rg_frame_view& View, const rg_road_overlay_info& Info, float RealDt);
	/** Texture 1x1 noire, tant qu'une texture de route est absente. Rendue par l'appelant (UPROPERTY). */
	static UTexture2D* CreateBlack();
	UTexture2D* Rubber = nullptr;   // PF_B8G8R8A8, W x H de l'info
	UTexture2D* Water = nullptr;    // PF_G8
	bool bHasRubber = false, bHasWater = false;

private:
	uint32 RubberSent = 0, WaterSent = 0;
	// Démarrent « assez anciens » : le premier envoi n'attend pas 0,25 s.
	float RubberSinceSend = 1.f, WaterSinceSend = 1.f;
	float LogCooldown = 0.f;
	bool bLogPending = false;
	int32 RubberW = 0, RubberH = 0, WaterW = 0, WaterH = 0;
};
