#pragma once

#include "CoreMinimal.h"

class ARacingEnvironment;

namespace RacingRender
{
	/** Quality = RG_QUALITY_* (0 Bas, 1 Moyen, 2 Haut, 3 Ultra). Applique la table de contrat-qualite.md ; Env nul = variables console seules. */
	void ApplyQuality(int32 Quality, ARacingEnvironment* Env);
	int32 CurrentQuality();
}
