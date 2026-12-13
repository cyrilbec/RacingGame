#pragma once

#include "CoreMinimal.h"
#include "rg_host.h"

class UTexture2D;

/** Champ de couverture nuageuse : portage du client Godot. Contrat : contrat-nuages.md. */
struct FRacingCloudField
{
	static constexpr int32 Size = 1024;
	static constexpr float PeriodMeters = static_cast<float>(RG_CLOUD_PERIOD_METERS);
	static constexpr int32 Seed = RG_CLOUD_COVERAGE_SEED;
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
