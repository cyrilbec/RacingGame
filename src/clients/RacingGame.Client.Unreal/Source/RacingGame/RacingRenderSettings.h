#pragma once

#include "CoreMinimal.h"
#include "rg_host.h"

class ARacingEnvironment;

namespace RacingRender
{
	/** Réglage fin lu une fois au démarrage (RG_HOST_RENDER_SETTING_*) ; RG_RENDER_AUTO (-1) ou erreur (-2) = préréglage inchangé. */
	void SetSetting(int32 Setting, int32 Value);
	/** Valeur décidée par l'hôte (rg_host_render_setting_effective), lue une fois au chargement ; aucun repli dans le client. */
	void SetDecided(int32 Setting, int32 Value);
	/** Valeur décidée par l'hôte, -1 si absente. */
	int32 Decided(int32 Setting);
	/** Valeur du réglage, -1 si absent. */
	int32 Setting(int32 Setting);
	/** Pourcentage du réglage, 100 si Auto ou absent. */
	int32 Percent(int32 Setting);
	/** Le choix enregistré, sinon la valeur du préréglage de qualité. */
	int32 PresetOrSetting(int32 Setting, int32 Preset);
	/** Applique les surcharges après la table du préréglage et la scalabilité (fin de ApplyQuality). */
	void ApplySettings(ARacingEnvironment* Env);
	/** Collision des grains et mottes : 0 coupée, 1 simple, 2 complète (Auto : complète). */
	int32 ParticleCollision();
	/** Fondu de proximité des particules : 0 sans fondu, 1 fondu (Auto : fondu). */
	float ParticleSoftFade();
}
