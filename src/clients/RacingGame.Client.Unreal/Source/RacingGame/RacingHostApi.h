#pragma once

#include "CoreMinimal.h"

THIRD_PARTY_INCLUDES_START
#pragma warning(disable : 4121)
#include "rg_host.h"
THIRD_PARTY_INCLUDES_END

/** Exports de la DLL de l'hôte, chargés à l'exécution (aucune bibliothèque liée). */
class RACINGGAME_API FRacingHostApi
{
public:
	~FRacingHostApi() { Unload(); }

	/** Charge la DLL (chemin absolu) et résout les exports. Échec : UE_LOG Error avec le chemin, rend false. */
	bool Load(const FString& DllPath);
	void Unload();
	bool IsLoaded() const { return Handle != nullptr; }

	int32 (*ApiVersion)() = nullptr;
	int32 (*FrameViewSize)() = nullptr;
	int32 (*Create)(const rg_host_options*, rg_host**) = nullptr;
	int32 (*Start)(rg_host*) = nullptr;
	int32 (*Tick)(rg_host*, double, rg_frame_view*) = nullptr;
	int32 (*NotifyKey)(rg_host*, int32) = nullptr;
	int32 (*SetFocused)(rg_host*, int32) = nullptr;
	int32 (*SendAction)(rg_host*, int32) = nullptr;
	int32 (*NextEvent)(rg_host*, rg_host_event*) = nullptr;
	int32 (*SessionInfo)(rg_host*, const rg_session_info**) = nullptr;
	void (*Destroy)(rg_host*) = nullptr;
	int32 (*LastError)(char*, int32) = nullptr;
	int32 (*SessionResolve)(const rg_host_options*, char*, int32, char*, int32) = nullptr;
	int32 (*NotifyPointer)(rg_host*, int32, float, float) = nullptr;
	/** Caméra libre : opération ponctuelle (op = FreeCameraOp) ; entrées de vol continues décidées par l'hôte (rg_host.h). */
	int32 (*SetFreeCamera)(rg_host*, int32, const float*, int32, int32, int32, float, float) = nullptr;
	int32 (*FreeCameraDragging)(rg_host*) = nullptr;
	int32 (*ReplayCommand)(rg_host*, int32, float) = nullptr;
	int32 (*RenderQuality)(rg_host*) = nullptr;
	/** Masque des effets graphiques actifs (bit = HostRenderEffect, contrat-effets.md) ; négatif = erreur. */
	int32 (*RenderEffects)(rg_host*) = nullptr;
	int32 (*DisplayMode)(rg_host*) = nullptr;
	int32 (*RoadFrame)(rg_host*, float, rg_vec3*, rg_vec3*) = nullptr;
	int32 (*RoadOverlay)(rg_host*, rg_road_overlay_info*) = nullptr;
	int32 (*CopyRoadTexture)(rg_host*, int32, uint8*, int32) = nullptr;
	int32 (*SkidPoints)(rg_host*, rg_skid_point*, int32) = nullptr;
	int32 (*VehicleVisual)(rg_host*, int32, const rg_vehicle_visual_info**) = nullptr;
	int32 (*SetAnchors)(rg_host*, const rg_camera_anchors*) = nullptr;
	int32 (*SetViewer)(rg_host*, const float[3], const float[3], const float[3]) = nullptr;
	int32 (*SetBodyBounds)(rg_host*, const float[3], const float[3]) = nullptr;
	int32 (*SetKeychainContacts)(rg_host*, const float*, const float*, const float*, const float*, float) = nullptr;
	int32 (*SetWiperGeometry)(rg_host*, const rg_wiper_geometry*) = nullptr;
	int32 (*SetWindscreen)(rg_host*, const rg_windscreen_frame*) = nullptr;
	int32 (*WindscreenWater)(rg_host*, rg_windscreen_water*) = nullptr;
	/** Échantillons FFB du dernier tick (API 16) : copie min(capacité, disponible) ; rend 0 ou négatif en cas d'erreur. */
	int32 (*CopyFfbTelemetry)(rg_host*, rg_ffb_sample*, int32, int32*) = nullptr;
	/** Géométrie d'un pneu mesurée sur le maillage (API 17) : roue 0 à 3, rayons et demi-largeur en mètres. */
	int32 (*SetTirePoints)(rg_host*, int32, const rg_vec3*, int32, rg_tire_geometry_view*) = nullptr;
	/** Points d'un pavé d'herbe (API 19) : rend leur nombre, négatif en cas d'erreur. */
	int32 (*GrassChunk)(rg_host*, int32, int32, rg_grass_point_view*, int32) = nullptr;
	/** Particules (API 21) : spawns de la dernière image (dst nul et capacité 0 : nombre disponible ; abandonnées en dernier) et apparences par genre. */
	int32 (*ParticleSpawns)(rg_host*, rg_particle_spawn*, int32, int32*) = nullptr;
	int32 (*ParticleLooks)(rg_host*, rg_particle_look*, int32) = nullptr;

	/** API 15, sans hôte : JSON de description (contrat-natif-scene.md), mémoire de la DLL libérée par ContentFree. */
	int32 (*ContentDescribeVehicle)(const char*, const char*, rg_blob*) = nullptr;
	void (*ContentFree)(rg_blob*) = nullptr;

	/** JSON UTF-8 de rg_content_describe_vehicle lu et libéré (rg_content_free). Faux sur erreur (journalisée). */
	bool DescribeVehicle(const FString& ContentDir, const FString& VehicleId, FString& OutJson) const;

	/** Dernier message d'erreur de l'hôte (thread appelant). */
	FString GetLastError() const;

private:
	void* Handle = nullptr;
	TArray<void*> FmodHandles;
};
