#pragma once

#include "CoreMinimal.h"

class UNiagaraComponent;
class UNiagaraSystem;

namespace RacingRender
{
	/** Fumée volumétrique (plan 85, prompt 08, réglage UnrealVolumetricParticles) : 0 sprites, 1 volumes hétérogènes (Auto : 0 à toutes les qualités). */
	int32 VolumetricSmoke();
	/** Applique le réglage (Value négatif : préréglage) : r.HeterogeneousVolumes, .Shadows et .Allowed = v ; v est repris
	 *  par ApplyVolumetricSmokeTo à la création du système de particules. */
	void ApplyVolumetricSmoke(int32 Value);
	/** Met les rendus de volume de NS_RgParticles (E_Smoke, E_Dust) en mode particules : le moteur ne sauvegarde pas ce mode (rendu
	 *  par émetteur au rechargement). Idempotent ; à appeler avant la création du composant. Rend le nombre de rendus de volume. */
	int32 PrepareVolumetricSmoke(UNiagaraSystem& System);
	/** Paramètres utilisateur du composant : User.VolumetricSmoke = v, User.SpriteSmoke = !v (un seul des deux rendus actif). */
	void ApplyVolumetricSmokeTo(UNiagaraComponent& Component);
}
