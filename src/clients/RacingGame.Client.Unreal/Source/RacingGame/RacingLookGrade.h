#pragma once

#include "CoreMinimal.h"
#include "Engine/Scene.h"

namespace RacingLook
{
	/** Étalonnage commun (plan 85, content/look/grading.json). Choix 0 : sans table (bOverride_ColorGradingLUT faux) ; 1 Diffusion, 2 Film ;
	 *  négatif (Auto) : préréglage, Diffusion. La table vient de /Game/Generated/Look/T_RgLut_<Nom> (tools/unreal/rg_lut_import.py). */
	void ApplyGrade(FPostProcessSettings& S, int32 Choice);
}
