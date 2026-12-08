#pragma once

#include "CoreMinimal.h"

class UCanvas;

// Overlay « Performances graphiques » (contrat-overlay.md) : affiché quand RG_HOST_RENDER_SETTING_PERF_OVERLAY vaut 1.
namespace RacingPerfOverlay
{
	/** Accumule une image dans la fenêtre de 0,5 s ; à l'échéance, reconstruit le texte. */
	void Tick(float DeltaSeconds);
	/** Dessine le texte et son fond ; Scale = hauteur d'écran / 1 080. */
	void Draw(UCanvas* Canvas, float Scale);
}
