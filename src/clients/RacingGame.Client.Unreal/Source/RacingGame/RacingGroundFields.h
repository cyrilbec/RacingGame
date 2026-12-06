#pragma once

#include "CoreMinimal.h"
#include "rg_host.h"

class UMaterialInstanceDynamic;
class URacingHostSubsystem;
class UTexture2D;
struct rg_frame_view;

/**
 * Herbe écrasée et ornières : textures calculées par l'hôte (rg_host_copy_road_texture, kinds RG_ROAD_TEXTURE_GRASS_DAMAGE et
 * RG_ROAD_TEXTURE_SOIL_RUTS), relues quand leur révision change (view.effects), au plus une fois toutes les 0,1 s chacune.
 * Portage de GroundFieldTextures.cs (Godot) : même fenêtre de 40,96 m, texel de 8 cm (herbe) et 4 cm (ornières), mêmes octets.
 * Les matériaux (M_RgGrassBlade, M_RgGroundSimple) lisent DamageTex / GroundGrassTex, GroundRutTex et leurs fenêtres.
 * Interrupteur : variable de console rg.GroundFields (1 par défaut).
 */
class RACINGGAME_API FRacingGroundFields
{
public:
	// Valeurs publiées par l'hôte (rg_host.h), jamais recopiées.
	static constexpr int32 GrassTexels = RG_GROUND_FIELD_TEXELS, RutTexels = RG_SOIL_RUT_TEXELS;
	static constexpr float GrassTexelMeters = RG_GRASS_TEXEL_MILLIMETERS * 0.001f, RutTexelMeters = RG_RUT_TEXEL_MILLIMETERS * 0.001f;

	static bool EffectOn();

	/** RGBA8 de l'hôte vers B8G8R8A8 (octets d'une texture Unreal). */
	static void RgbaToBgra(const uint8* Rgba, int32 Pixels, uint8* Bgra);

	/** À chaque image après le tick de l'hôte. */
	void Update(const URacingHostSubsystem& Host, const rg_frame_view& View, float RealDt);

	UTexture2D* Grass = nullptr;   // PF_B8G8R8A8, 512 x 512 ; tenue par l'acteur qui l'appelle (ramasse-miettes)
	UTexture2D* Ruts = nullptr;    // PF_G8, 1024 x 1024
	UTexture2D* Verge = nullptr;   // PF_G8, 512 x 512 : distance au bitume et aux vibreurs (5 m sur 255), kind RG_ROAD_TEXTURE_VERGE
	bool bHasGrass = false, bHasRuts = false, bHasVerge = false;
	static constexpr int32 VergeTexels = RG_VERGE_TEXELS;
	static constexpr float VergeWindowMeters = RG_VERGE_WINDOW_METERS, VergeMaxMeters = RG_VERGE_MAX_METERS;
	/** Fenêtre des bas-côtés (origine X, origine Z, taille, distance maximale codée) ; taille 0 : circuit sans bord de piste ou effet coupé. */
	FLinearColor VergeWindow() const;

	/** Fenêtres (origine X, origine Z, taille, texel) en mètres Godot ; taille 0 : champ absent ou effet coupé. */
	FLinearColor GrassWindow() const;
	FLinearColor RutWindow() const;
	/** Pose textures et fenêtres sur un matériau ; grass seul pour les brins (Ground : aussi les ornières). */
	void Apply(UMaterialInstanceDynamic* Material, bool bGround) const;

private:
	uint32 GrassSent = 0, RutSent = 0;
	float GrassSince = 1.f, RutSince = 1.f;
	FVector2f Origin = FVector2f::ZeroVector, VergeOrigin = FVector2f::ZeroVector;
	uint32 VergeSent = 0;
	float VergeSince = 1.f;
};
