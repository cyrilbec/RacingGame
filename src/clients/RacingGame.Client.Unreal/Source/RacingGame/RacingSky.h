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
	/** Nuit (plan 89) : lune au-dessus de l'horizon (disque, éclairement et couleur publiés non nuls). Faux en mode 0. */
	bool bMoonUp = false;
	/** Direction vers la lune, repère Unreal. */
	FVector ToMoon = FVector::UpVector;
	/** Orientation de la seconde lumière directionnelle (elle pointe vers -ToMoon). */
	FRotator MoonRotation = FRotator(-48.f, 214.2f, 0.f);
	/** Éclairement de la lune relatif au soleil de référence (view.sky.moon_illuminance_rel). */
	float MoonIlluminanceRel = 0.f;
	FLinearColor MoonColor = FLinearColor::White;
	/** Éclat de surface équivalent pleine lune (l'éclairement relatif contient la loi de phase), fois disc. */
	float MoonSurface = 0.f;
	float MoonDisc = 0.f;
	float StarVisibility = 0.f;
	/** Colonnes de la rotation équatorial J2000 vers monde, repère Unreal : le ciel lit eq = (X.d, Y.d, Z.d). */
	FVector CelX = FVector::ForwardVector;
	FVector CelY = FVector::RightVector;
	FVector CelZ = FVector::UpVector;
	/** 2^(-ExposureOffsetEv) : l'exposition de nuit est abaissée, les astres émissifs la compensent. */
	float ExposureGain = 1.f;
};

namespace RacingSky
{
	/** Convertit view.sky. Mode 0 : état inactif. */
	FRacingSkyState Evaluate(const rg_sky_view& Sky);
	/** Plage d'exposition automatique (min, max) de la date : 15,0 + offset -/+ 0,5. */
	void ExposureRange(float OffsetEv, float& OutMin, float& OutMax);
	/** Émission des étoiles (cd/m2 par unité de texture) et du disque lunaire (cd/m2 pour l'éclat de surface relatif 1), avant compensation. */
	constexpr float StarNits = 0.04f;
	constexpr float MoonDiscNits = 1500.f;
	/** Éclairement de la lune en lux : 100 000 lx x MoonIlluminanceRel (contrat-nuit-modele.md). */
	constexpr float MoonReferenceLux = 100000.f;
	/** Atténuation des astres derrière les nuages volumétriques (le dôme est translucide) : 1 ciel dégagé, 0 couvert. */
	float CloudVeil(float Cover);
	/** Vrai si la direction a bougé de plus de 0,5° : le SkyLight se recapture. */
	bool NeedsRecapture(const FVector& Last, const FVector& Now);
}
