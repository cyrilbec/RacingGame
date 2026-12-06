#pragma once

#include "CoreMinimal.h"

class UTexture2D;

/** Champ de couverture nuageuse : portage de CloudField.cs (client Godot). Contrat : contrat-nuages.md. */
struct FRacingCloudField
{
	static constexpr int32 Size = 1024;
	static constexpr float PeriodMeters = 12000.f;
	static constexpr int32 Seed = 37;
	/** Vitesse de repli (pluie : inclinaison des gouttes). */
	static constexpr float WindSpeed = 6.f;
	/** Vitesse des nuages : max(MinimumWindSpeed ; WindSpeedFactor · Um) (contrat-publication.md). */
	static constexpr float MinimumWindSpeed = 3.f;
	static constexpr float WindSpeedFactor = 1.5f;
	static constexpr float WindAzimuthDegrees = 45.f;
	/** Extinction par metre a densite 1, posee sur l'instance de M_RgCloud (0,04 donne un voile uniforme). */
	static constexpr float ExtinctionScale = 0.005f;

	/** Perlin 5 octaves, periodique sur 1024, graine 37, puis egalise par rang : Size*Size octets. */
	static void Generate(TArray<uint8>& Out);
	/** Texture transitoire PF_G8, lineaire (sRGB faux), adressage repete, filtrage bilineaire. */
	static UTexture2D* CreateTexture();
};
