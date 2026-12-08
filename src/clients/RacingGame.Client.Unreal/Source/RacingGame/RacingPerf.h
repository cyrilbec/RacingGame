#pragma once

#include "CoreMinimal.h"

class ARacingEnvironment;

/** Réglages Unreal de latence et de rendu (plan 95) : lus depuis RacingRender::Setting, -1 = Auto. */
namespace RacingPerf
{
	/** 0 coupé, 1 actif, 2 boost ; Auto -> 1. */
	int32 Reflex();
	/** 0 = coupée ; Auto -> PresetTargetFps. */
	int32 DynamicTargetFps(int32 PresetTargetFps);
	/** 0 ou 1 ; Auto -> Quality >= 2 ? 1 : 0. */
	int32 MegaLights(int32 Quality);
	/** 0 = SDR ; Auto -> 0. */
	int32 HdrNits();
	/** Capture ou rendu de replay demandés : Reflex, résolution dynamique et HDR coupés. */
	bool IsOffline();
	/** Applique les réglages du module (vide au prompt 01 ; corps ajoutés par les prompts suivants). Env peut être nul. */
	void Apply(int32 Quality, int32 PresetTargetFps, ARacingEnvironment* Env);
	/** Appelée à chaque image de conduite : ligne de journal RG_PERF toutes les 5 s (rien hors ligne). */
	void Sample(float DeltaSeconds);
}
