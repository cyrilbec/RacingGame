#pragma once

#include "CoreMinimal.h"

class ARacingEnvironment;

namespace RacingRender
{
	/** Quality = RG_QUALITY_* (0 Bas, 1 Moyen, 2 Haut, 3 Ultra). Applique la table de contrat-qualite.md ; Env nul = variables console seules. */
	void ApplyQuality(int32 Quality, ARacingEnvironment* Env);
	int32 CurrentQuality();
	/** Mirage de chaleur admis par le prereglage (contrat-qualite.md : Haut et Ultra). */
	bool MirageAllowed();
	/** Densité des brins d'herbe, en multiple de celle de Godot (contrat-sols.md, « Herbe » ; 0 : aucun brin). */
	float GrassDensity();
	/** Pluie vivante sur la route (contrat-pluie.md, « Qualité ») : octaves d'anneaux (0-2) ; impacts et ruissellement (0-1). */
	int32 RippleQuality();
	int32 RoadEffects();
	/** Nombre maximal de gouttes de pluie (plan 51, contrat-particules.md). */
	int32 MaxRainDrops();
	/** Nombres maximaux de particules de gerbes (toutes roues) et de bouffées de brume du préréglage courant. */
	int32 MaxSprayParticles();
	int32 MaxMistPuffs();
	/** Nombre maximal d'émissions des pneus (fumée, vapeur, poussière, débris ; toutes roues) du préréglage courant. */
	int32 MaxTireEmissions();
}
