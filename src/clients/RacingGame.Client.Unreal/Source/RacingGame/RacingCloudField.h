#pragma once

#include "CoreMinimal.h"

class UTexture2D;

/** Champ de couverture nuageuse : portage de CloudField.cs (client Godot). Contrat : contrat-nuages.md. */
struct FRacingCloudField
{
	static constexpr int32 Size = 1024;
	static constexpr float PeriodMeters = 12000.f;
	static constexpr int32 Seed = 37;
	static constexpr float WindSpeed = 6.f;
	static constexpr float WindAzimuthDegrees = 45.f;

	/** Perlin 5 octaves, periodique sur 1024, graine 37, puis egalise par rang : Size*Size octets. */
	static void Generate(TArray<uint8>& Out);
	/** Texture transitoire PF_G8, lineaire (sRGB faux), adressage repete, filtrage bilineaire. */
	static UTexture2D* CreateTexture();
};
