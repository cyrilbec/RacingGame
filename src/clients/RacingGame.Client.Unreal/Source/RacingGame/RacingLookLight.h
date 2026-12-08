#pragma once

#include "CoreMinimal.h"
#include "Engine/Scene.h"

class ARacingEnvironment;

namespace RacingRender
{
	/** Reflets et débruitage (plan 85, contrat-unreal.md) : UnrealRayReconstruction, UnrealReflectionLighting, UnrealReflectionBounces,
	 *  UnrealTranslucentReflections. Value négatif (Auto) : préréglage courant (LightPreset). Env nul : variables console seulement. */
	void ApplyLight(int32 Setting, int32 Value, ARacingEnvironment* Env);
	/** Idem sur des réglages de post-traitement locaux (nullptr : variables console seules). */
	void ApplyLightTo(FPostProcessSettings* S, int32 Setting, int32 Value);
	/** Valeur du préréglage courant (colonnes de RacingRenderQuality.cpp) pour l'un des quatre réglages. */
	int32 LightPreset(int32 Setting);
	/** Vrai pour l'un des quatre réglages. */
	bool IsLightSetting(int32 Setting);
}
