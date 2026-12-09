#pragma once

#include "CoreMinimal.h"
#include "RacingHostApi.h"

class UNiagaraComponent;

namespace RacingRender
{
	/** Réglages de la fumée des pneus : valeur forcée dans le launcher, sinon préréglage de la qualité (copie de RenderSettingTable). */
	struct FTireSmokeOptions
	{
		int32 LifeSeconds = 5;   // persistance
		int32 Shading = 2;       // 0 sans relief, 1 relief, 2 relief et contre-jour
		int32 Motion = 2;        // 0 simple, 1 tourbillons et vent, 2 et sillage de la voiture
		int32 Emission = 2;      // bouffées par bouffée de l'hôte, réparties sur la trajectoire
		int32 Detail = 1;        // 0 silhouette fixe, 1 animée, 2 animée avec fondu entre images
	};

	FTireSmokeOptions TireSmokeOptions();
	/** Préréglage seul de la qualité 0 (Bas) à 3 (Ultra). */
	FTireSmokeOptions TireSmokePreset(int32 Quality);

	/** Durée, taille, montée et opacité de E_Smoke, à partir de l'apparence publiée par l'hôte. */
	void ApplyTireSmokeLook(UNiagaraComponent& Component, const rg_particle_look& Smoke, const FTireSmokeOptions& Options);
	/** Vent et sillage de l'image courante. */
	void UpdateTireSmokeMotion(UNiagaraComponent& Component, const rg_frame_view& View, const FTireSmokeOptions& Options);
	/** Remplace chaque bouffée de fumée par Emission bouffées réparties sur le trajet de la voiture pendant l'image et sur la
	 *  largeur du pneu. Emission = 1 : lot inchangé. Les autres genres ne sont jamais touchés. */
	void SpreadTireSmoke(TArray<rg_particle_spawn>& Spawns, const FVector& CarVelocityCmS, float DeltaSeconds, int32 Emission);
}
