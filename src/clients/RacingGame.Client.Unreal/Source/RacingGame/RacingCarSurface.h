#pragma once

#include "CoreMinimal.h"
#include "RacingHostApi.h"

/** Incandescence d'un disque : couleur linéaire et énergie (unités de Godot, 0 à 6). */
struct FRacingDiscGlow
{
	FLinearColor Color = FLinearColor(0.f, 0.f, 0.f, 1.f);
	float Energy = 0.f;
};

/**
 * État de surface de la voiture (saleté, mouillé, poussière de frein, rayures, incandescence), intégré depuis l'image de l'hôte.
 * Portage de Vehicle/VehicleSurfaceState.cs (client Godot) : mêmes constantes, mêmes entrées. Aucune allocation.
 */
struct RACINGGAME_API FRacingCarSurfaceState
{
	float Spray = 0.f, Front = 0.f, Top = 0.f, Dust = 0.f, Wet = 0.f, Bugs = 0.f, Rubber = 0.f;
	/** (avant, arrière, gauche, droite), 0-1. */
	FVector4f Scratch = FVector4f(0.f, 0.f, 0.f, 0.f);
	/** Roues AvG, AvD, ArG, ArD. */
	FRacingDiscGlow Glow[4];

	void Step(const rg_frame_view& View, float Dt);
	void Reset() { *this = FRacingCarSurfaceState(); }

	/** Saleté unique des maîtres (paramètre Dirt) : plus forte des trois couches de Godot, l'avant pondéré par 0,7 comme dans surface_dirt. */
	float DirtLevel() const;

	/** Rouge sombre à 450 °C, orange à 750, blanc jaune à 950 ; énergie 6 g², g = smoothstep(450, 900, T). */
	static FRacingDiscGlow DiscGlow(float TemperatureC);
};
