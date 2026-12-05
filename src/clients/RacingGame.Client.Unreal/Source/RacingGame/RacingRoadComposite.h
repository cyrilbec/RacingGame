#pragma once

#include "CoreMinimal.h"

/** Décalque de couleur de la route : valeur et opacité écrites par M_RgRoadColor. */
struct FRacingRoadColorDecal
{
	float Opacity = 0.f;
	FVector3f Value = FVector3f::ZeroVector;
};

/** Décalque de surface de la route : rugosité, spéculaire et opacité écrites par M_RgRoadSurface. */
struct FRacingRoadSurfaceDecal
{
	float Opacity = 0.f;
	float Roughness = 0.f;
	float Specular = 0.5f;
};

/** Ruissellement sur la route : pente de la normale, direction de descente et vitesse de l'eau (m/s). */
struct FRacingRoadRunoff
{
	bool bActive = false;
	float Slope = 0.f;
	FVector2f Direction = FVector2f::ZeroVector;
	float Speed = 0.f;
};

namespace RacingRoad
{
	// Miroir de la direction de FRgRoad::RgRunoff (Shaders/RgRoad.ush) ; pente < 0,01 : aucun ruissellement.
	FRacingRoadRunoff RunoffDirection(const FVector3f& Normal);
	// Miroirs de FRgRoad::Color et FRgRoad::Surface (Shaders/RgRoad.ush) : composition d'une chaîne de lerp sur une base inconnue.
	FRacingRoadColorDecal ComposeColor(float BaseAlpha, const FVector3f& BaseColor, float WaterAlpha);
	FRacingRoadSurfaceDecal ComposeSurface(float BaseAlpha, float BaseRoughness, float W, float Standing);
	// Miroir de FRgRoad::SubstrateSpecular : spéculaire à écrire pour que le DBuffer sous Substrate, qui pondère le F0 de la
	// route par l'opacité du décalque de couleur, rende le mélange de ComposeSurface.
	float SubstrateSpecular(float Specular, float SurfaceOpacity, float ColorOpacity);
}
