#pragma once

#include "CoreMinimal.h"

class UWorld;

namespace RacingRender
{
	/** Réglage de végétation de MPC_RgVegetation (plan 86). Setting : RG_HOST_RENDER_SETTING_UNREAL_LEAF_TRANSMISSION
	 *  (Value 0 coupée, 1 active, négatif = Auto : préréglage, active dès Moyen). Sans monde ou sans collection : ne fait rien. */
	void ApplyVegetationLook(int32 Setting, int32 Value, UWorld* World);
	/** Valeur courante de LeafTransmission dans l'instance de collection du monde, -1 si absente. */
	float LeafTransmissionValue(UWorld* World);
	/** GrassVariation de MPC_RgWind (plan 86 ; MPC_RgVegetation est hors de portée du matériau d'herbe : deux collections au plus) : Value 0 uniforme, 1 variée, négatif = Auto (variée dès Moyen). Lu par M_RgGrass (couleur et hauteur des brins). */
	void ApplyGrassVariation(int32 Value, UWorld* World);
	/** Valeur courante de GrassVariation dans l'instance de collection du monde, -1 si absente. */
	float GrassVariationValue(UWorld* World);
}
