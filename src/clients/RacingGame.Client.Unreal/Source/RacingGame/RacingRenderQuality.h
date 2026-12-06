#pragma once

#include "CoreMinimal.h"

class ARacingEnvironment;

namespace RacingRender
{
	/** Rang du bit de HostRenderEffect (contrat-effets.md, jamais réordonné). Seuls ceux qui ont un équivalent Unreal sont nommés. */
	enum EEffect : int32
	{
		FxAutoExposure = 1, FxVolumetricClouds = 2, FxCloudShadows = 3, FxVolumetricFog = 5, FxMotionBlur = 6, FxHeatHaze = 7,
		FxScatter = 8, FxColorGrade = 12, FxFilmFinish = 13, FxSsao = 14, FxSsr = 16,
		FxWindTrees = 17, FxWindBranches = 18, FxWindGrass = 19, FxWindImpostors = 20, FxWindWake = 21,
	};
	/** Masque des effets actifs relu à chaque démarrage (rg_host_render_effects) ; tous actifs par défaut. */
	void SetEffects(int32 Mask);
	int32 EffectMask();
	bool EffectActive(int32 Bit);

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
