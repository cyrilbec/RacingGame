#pragma once

#include "CoreMinimal.h"
#include "Engine/Scene.h"

class ARacingEnvironment;

namespace RacingRender
{
	/** Optique et atmosphère (plan 85, contrat-unreal.md) : LensEffects, UnrealBloomMethod, VolumetricFogQuality, LightShafts.
	 *  Value négatif (Auto) : préréglage courant (OpticsPreset). Env nul : variables console seulement. */
	void ApplyOptics(int32 Setting, int32 Value, ARacingEnvironment* Env);
	/** Idem sur des réglages de post-traitement locaux (nullptr : variables console seules). */
	void ApplyOpticsTo(FPostProcessSettings* S, int32 Setting, int32 Value);
	/** Profondeur de champ, réévaluée à chaque image : Value = DepthOfField (négatif : préréglage), Replay = rejeu actif,
	 *  Interior = vue intérieure affichée, FocusCm = distance caméra -> voiture suivie. */
	void UpdateDepthOfField(ARacingEnvironment* Env, int32 Value, bool bReplay, bool bInterior, float FocusCm);
	void UpdateDepthOfFieldTo(FPostProcessSettings& S, int32 Value, bool bReplay, bool bInterior, float FocusCm);
	/** Valeur du préréglage courant (contrat-reglages.md, colonnes Bas / Moyen / Haut / Ultra). */
	int32 OpticsPreset(int32 Setting);
	/** Vrai pour l'un des réglages traités par ApplyOptics (DepthOfField exclu : UpdateDepthOfField). */
	bool IsOpticsSetting(int32 Setting);
}
