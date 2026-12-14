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
	/** Mode photo : profondeur de champ (mise au point, ouverture, capteur 36 mm) et décalage d'exposition en IL ajouté à
	 *  l'existant (0). Inactif : exposition rétablie et capteur par défaut ; la profondeur de champ reste celle de UpdateDepthOfField. */
	void UpdatePhotoTo(FPostProcessSettings& S, float BaseExposureEv, bool bActive, float FNumber, float FocusMeters, float ExposureEv, float NearSharpMeters, float FarSharpMeters);
	void UpdatePhoto(ARacingEnvironment* Env, bool bActive, float FNumber, float FocusMeters, float ExposureEv, float NearSharpMeters, float FarSharpMeters);
	/** Valeur du préréglage courant (contrat-reglages.md, colonnes Bas / Moyen / Haut / Ultra). */
	int32 OpticsPreset(int32 Setting);
	/** Vrai pour l'un des réglages traités par ApplyOptics (DepthOfField exclu : UpdateDepthOfField). */
	bool IsOpticsSetting(int32 Setting);
}
