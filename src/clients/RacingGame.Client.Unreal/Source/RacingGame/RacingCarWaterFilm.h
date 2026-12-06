#pragma once

#include "CoreMinimal.h"
#include "RacingHostApi.h"
#include "RacingCarWaterFilm.generated.h"

class UMaterialInstanceDynamic;
class UTexture;
class UTextureRenderTarget2D;

/**
 * Film d'eau de la carrosserie, en projection vue de dessus (v = 0 avant, u = 0 gauche) : deux cibles de rendu 256² (R16F) en alternance,
 * chacune écrite par M_RgCarWaterFilmStep depuis l'autre. Portage de Vehicle/WaterFilm.cs (client Godot). Sans rendu : film inactif.
 */
USTRUCT()
struct RACINGGAME_API FRacingCarWaterFilm
{
	GENERATED_BODY()

	/** Crée les cibles et les instances du pas. Faux (journalisé si le maître manque) : film inactif. */
	bool Create(UObject* Owner);
	/** Un pas par image avec les paramètres publiés par l'hôte (view.surface.water_film). */
	void Step(UObject* WorldContext, const rg_water_film_view& Film);
	/** Vide les deux cibles (nouveau départ). */
	void Reset(UObject* WorldContext);
	/** Cible écrite en dernier ; nullptr si le film est inactif. */
	UTexture* Texture() const;

private:
	UPROPERTY() TObjectPtr<UTextureRenderTarget2D> Targets[2];
	/** Passes[i] écrit Targets[i] et lit l'autre. */
	UPROPERTY() TObjectPtr<UMaterialInstanceDynamic> Passes[2];
	int32 Write = 0;
};
