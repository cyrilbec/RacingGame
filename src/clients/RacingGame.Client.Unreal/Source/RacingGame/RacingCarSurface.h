#pragma once

#include "CoreMinimal.h"
#include "RacingHostApi.h"

/** Incandescence d'un disque : couleur linéaire et énergie publiées par l'hôte (view.surface.disc_glow). */
struct FRacingDiscGlow
{
	FLinearColor Color = FLinearColor(0.f, 0.f, 0.f, 1.f);
	float Energy = 0.f;
};

/**
 * État de surface de la voiture (saleté, mouillé, poussière de frein, rayures, incandescence) tel que publié par l'hôte
 * (view.surface, plan 68). Le client applique : aucune intégration ni règle ici.
 */
struct RACINGGAME_API FRacingCarSurfaceState
{
	float Spray = 0.f, Front = 0.f, Top = 0.f, Dust = 0.f, Wet = 0.f, Bugs = 0.f, Rubber = 0.f, Scratch = 0.f;
	/** Roues AvG, AvD, ArG, ArD. */
	FRacingDiscGlow Glow[4];

	/** Copie la vue publiée. */
	void Apply(const rg_vehicle_surface_view& Surface);
	void Reset() { *this = FRacingCarSurfaceState(); }

	/** Saleté unique des maîtres (paramètre Dirt) : plus forte des trois couches, l'avant pondéré par 0,7 comme dans surface_dirt. */
	float DirtLevel() const;
};
