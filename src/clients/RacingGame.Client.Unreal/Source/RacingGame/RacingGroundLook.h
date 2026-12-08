#pragma once

#include "CoreMinimal.h"

class UMaterialInterface;

namespace RacingRender
{
	/** Réglage du sol (plan 86). Setting : RG_HOST_RENDER_SETTING_UNREAL_SCANNED_SURFACES ; Value 0 d'origine, 1 scannés,
	 *  négatif = Auto (préréglage : scannés dès Moyen). Mémorise le choix lu par ARacingRoadSurface au rattachement du sol. */
	void ApplyGroundLook(int32 Setting, int32 Value);
	/** Matériaux scannés actifs (choix mémorisé, ou préréglage si Auto). */
	bool ScannedSurfacesActive();
	/** Chemin du matériau de sol à utiliser pour SourcePath : SourcePath + "_Scan" (jumeau créé à l'import) si les scannés sont actifs, sinon SourcePath. */
	FString GroundSourcePath(const FString& SourcePath);
	/** Jumeau scanné de Source (même dossier, nom + "_Scan") quand les scannés sont actifs et que le jumeau existe ; sinon Source. */
	UMaterialInterface* ChooseGroundMaterial(UMaterialInterface* Source);
}
