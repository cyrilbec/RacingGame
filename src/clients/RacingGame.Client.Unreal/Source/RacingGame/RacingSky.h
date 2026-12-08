#pragma once

#include "CoreMinimal.h"
#include "rg_host.h"

/** Soleil, brouillard et exposition à l'heure choisie (view.sky, contrat-eclairage-ciel.md). Mode 0 : bActive faux, rien n'est appliqué. */
struct FRacingSkyState
{
	bool bActive = false;
	/** Orientation de la lumière directionnelle (elle pointe vers -SunDirection). */
	FRotator SunRotation = FRotator(-48.f, 214.2f, 0.f);
	/** Direction vers le soleil, repère Unreal (x, -y, z) du vecteur ISO. */
	FVector ToSun = FVector::UpVector;
	/** Facteur d'intensité du soleil (disque). */
	float SunScale = 1.f;
	/** Transmittance relative / max, appliquée à l'inscattering directionnel du brouillard. */
	FLinearColor DirectionalTint = FLinearColor::White;
	/** Facteur de la luminance d'inscattering du brouillard. */
	float SkyIlluminance = 1.f;
	float ExposureOffsetEv = 0.f;
};

namespace RacingSky
{
	/** Convertit view.sky. Mode 0 : état inactif. */
	FRacingSkyState Evaluate(const rg_sky_view& Sky);
	/** Plage d'exposition automatique (min, max) de la date : 15,0 + offset -/+ 0,5. */
	void ExposureRange(float OffsetEv, float& OutMin, float& OutMax);
	/** Vrai si la direction a bougé de plus de 0,5° : le SkyLight se recapture. */
	bool NeedsRecapture(const FVector& Last, const FVector& Now);
}
