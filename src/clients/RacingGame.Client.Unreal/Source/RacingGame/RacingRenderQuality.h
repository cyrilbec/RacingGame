#pragma once

#include "CoreMinimal.h"
#include "rg_host.h"

class ARacingEnvironment;
class UInstancedStaticMeshComponent;

namespace RacingRender
{
	/** Masque des effets actifs relu à chaque démarrage (rg_host_render_effects) ; tous actifs par défaut. */
	void SetEffects(int32 Mask);
	int32 EffectMask();
	/** Bit = RG_HOST_RENDER_EFFECT_<NOM> (rg_frame_view.h, généré). */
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
	/** Nombre maximal de bouffées de brume du préréglage courant. */
	int32 MaxMistPuffs();
	/** Distance (cm) au-delà de laquelle le vent ne déplace plus les arbres. */
	int32 TreeWindDistanceCm();
	/** Faux : l'ombre des arbres reste en cache, figée malgré le vent. */
	bool TreeShadowsAnimated();
	/** Envoie au rendu des instances modifiées ; bCountChanged : leur nombre a changé. */
	void PushInstanceChanges(UInstancedStaticMeshComponent& Component, bool bCountChanged);
	/** Préréglage courant d'un réglage de reflets (RacingLookLight.h), valeur du contrat-reglages.md. */
	int32 LightPreset(int32 Setting);
}
