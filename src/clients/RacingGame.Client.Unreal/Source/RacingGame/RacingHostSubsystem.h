#pragma once

#include "CoreMinimal.h"
#include "Containers/Queue.h"
#include "Subsystems/GameInstanceSubsystem.h"
#include "RacingHostApi.h"
#include "RacingVehicleScene.h"
#include "RacingHostSubsystem.generated.h"

/** Possède l'hôte natif (une instance par partie). Tous les appels viennent du thread du jeu. */
UCLASS()
class RACINGGAME_API URacingHostSubsystem : public UGameInstanceSubsystem
{
	GENERATED_BODY()

public:
	virtual void Deinitialize() override;

	/** Choix de la partie sans hôte ni verrou (rg_session_resolve, mêmes options que CreateHost : -session=, identifiants des réglages). */
	bool ResolveSession(FString& OutVehicleId, FString& OutStageId);
	/** Hwnd nul : aucun périphérique exclusif. Rend false (et journalise) en cas d'échec ; la partie continue sans hôte. */
	bool CreateHost(void* Hwnd, bool bAudio);
	bool StartHost();
	/** Périphériques simulés des vérifications (rg_host_options.simulated_controls) ; à fixer avant CreateHost, faux en jeu. */
	bool bSimulatedControls = false;
	/** Rend nullptr si aucun hôte ou en cas d'erreur. Vide le journal de l'hôte et ses événements. */
	const rg_frame_view* TickHost(float Dt);
	const rg_session_info* GetSessionInfo() const { return SessionInfo; }
	/** Table de liaison de bord de piste (API 26), lue au demarrage ; ordre SessionInfo.trackside_objects. */
	const TArray<rg_trackside_binding>& GetTracksideBindings() const { return TracksideBindingTable; }
	/** Poses de bord de piste de la derniere image (rg_host_trackside_objects, repere du moteur, cm). */
	const TArray<rg_trackside_object>& GetTracksideObjectPoses() const { return TracksideObjectPoses; }
	void ReadTracksideBindings();
	void NotifyKey(int32 KeyCode);
	/** Souris : kind = RG_POINTER_*, x et y bruts (pixels ou crans) ; le sens est donné par l'hôte. */
	void NotifyPointer(int32 Kind, float X, float Y);
	/** Caméra libre : opération ponctuelle de l'hôte (FreeCameraOp, rg_host_set_free_camera) ; les entrées de vol viennent des touches notifiées. */
	bool SetFreeCameraOp(int32 Op, float A = 0.f, float B = 0.f);
	/** Vrai pendant un glisser de la caméra libre : souris à capturer (rg_host_free_camera_dragging). */
	bool IsFreeCameraDragging() const;
	/** Commande de rejeu (ReplayCommandKind : 0 pause, 1 plus vite, 2 moins vite, 3 vitesse d'indice Value, 4 redémarrer ; rg_host_replay_command). */
	bool SendReplayCommand(int32 Kind, float Value = 0.f);
	/** Action de l'hôte (HostAction : 1 = vue suivante...). Faux sans hôte ou sur erreur. */
	bool SendAction(int32 Action);
	/** Ancrages de caméra lus sur le modèle (rg_host_set_anchors). Faux sans hôte ou sur erreur (journalisé une fois). */
	bool SetAnchors(const rg_camera_anchors& Anchors);
	/** Pose de la caméra affichée (rg_host_set_viewer) : repère du moteur, cm ; écouteur audio de l'image suivante. Faux sans hôte ou sur erreur (journalisé une fois). */
	bool SetViewer(const FVector& Position, const FVector& Forward, const FVector& Up);
	/** Boîte de la caisse (ISO 8855, m, repère de la voiture) : l'hôte en déduit capot et arrière (rg_host_set_body_bounds). */
	bool SetBodyBounds(const rg_vec3& Min, const rg_vec3& Max);
	/** Volumes de contact de la peluche (rg_host_set_keychain_contacts, API 18) : repere du modele, metres, relatifs au pivot ; un pointeur nul retire le groupe. */
	bool SetKeychainContacts(const float* BoxMin, const float* BoxMax, const float* GlassPoint, const float* GlassNormal, float LoopToCenterM) const;
	/** Pare-brise lu sur le modèle (rg_host_set_windscreen). Faux sans hôte ou sur erreur (journalisé une fois). */
	bool SetWindscreen(const rg_windscreen_frame& Frame);
	/** Eau du pare-brise de la dernière image (rg_host_windscreen_water) ; nullptr sans hôte, avant le premier tick ou sur erreur. */
	const rg_windscreen_water* GetWindscreenWater();
	/** Dernière image publiée (pause_state, resume_countdown) ; nullptr avant le premier tick. */
	const rg_frame_view* GetLastView() const { return bHasView ? View.Get() : nullptr; }
	/** Notice de l'hôte, gardée 2 s ; vide ensuite. */
	FString GetNotice() const;
	/** Texte de l'événement de panne de l'hôte, vide sans panne (bandeau de panne du HUD). */
	FString GetFaultDetail() const;
	void SetFocused(bool bInFocus);
	bool IsFocused() const { return bFocused; }
	/** Clavier lu par l'hôte (is_key_down) : actif par défaut seulement si une fenêtre existe. À appeler après CreateHost. */
	bool IsKeyboardEnabled() const { return bKeyboardEnabled; }
	void SetKeyboardEnabled(bool bEnabled) { bKeyboardEnabled = bEnabled; }
	/** Mode d'affichage et qualité publiés par l'hôte -> UGameUserSettings. À appeler après StartHost, avec une fenêtre. */
	void ApplyDisplaySettings();
	/** Repère de route à une station (m) : centre (cm, repère du moteur) et direction horizontale unitaire. Faux sans hôte ou sur erreur de l'export. */
	bool RoadFrame(float StationM, FVector& OutCenterCm, FVector& OutForward) const;
	/** Visuel du véhicule (0 = joueur, 1..n = adversaires) : pointeur valable jusqu'à DestroyHost. Nul sans hôte ou sur erreur (journal LogRacingHost, une fois). */
	const rg_vehicle_visual_info* GetVehicleVisual(int32 Vehicle) const;
	/** Description de scène d'un véhicule (rg_content_describe_vehicle), lue une fois par véhicule puis gardée. Faux si illisible (journalisé). */
	bool DescribeVehicle(const FString& VehicleId, RacingVehicleScene::FScene& Out);
	/** Éclairage de nuit d'une spéciale (bloc nightLights de rg_content_describe_stage) et, si OutRender n'est pas nul, ses réglages d'image look.render.unreal de la même lecture. Faux si la description est illisible (journalisé). */
	bool DescribeNightLights(const FString& StageId, RacingStageScene::FNightLights& Out, RacingStageScene::FRenderLook* OutRender = nullptr) const;
	/** Maillage et grilles de la superposition de route (pointeurs valables jusqu'à DestroyHost). Faux sans hôte ou sur erreur (journal LogRacingHost, une fois) ; ready = 0 rend vrai, l'appelant réessaie à une image suivante. */
	bool GetRoadOverlay(rg_road_overlay_info& Out) const;
	/** Texture de route Kind (RG_ROAD_TEXTURE_*) de la dernière image dans Out. Rend la taille écrite ; 0 = absente, < 0 = erreur. */
	int32 CopyRoadTexture(int32 Kind, TArray<uint8>& Out) const;
	/** Échantillons FFB du dernier tick dans Out[0..Capacity) (rg_host_copy_ffb_telemetry) ; rend le nombre écrit, 0 sans hôte, négatif en cas d'erreur. */
	int32 CopyFfbTelemetry(rg_ffb_sample* Out, int32 Capacity) const;
	/** Sommets d'un pneu (rg_host_set_tire_points) : roue 0 à 3, repère de la roue, mètres ; l'hôte les mesure, effet à l'image suivante. */
	bool SetTirePoints(int32 Wheel, TConstArrayView<rg_vec3> PointsAfd, rg_tire_geometry_view& OutGeometry) const;
	/** Exports de verification (API 19, hors image) : faux sans hote ou sur erreur (journalise). Les textes rendus sont vides si la commande est acceptee. */
	bool SetSimulatedConnected(const FString& Fixture, bool bConnected) const;
	bool SetSimulatedAxis(const FString& Fixture, int32 Code, float Value) const;
	bool SetSimulatedButton(const FString& Fixture, int32 Code, bool bDown) const;
	FString AdjustCockpit(const FString& Action) const;
	bool AdjustSeat(const FString& Action) const;
	FString DuplicateProfile(const FString& Name) const;
	bool ForceTireShape(int32 Wheel, float Radial, float Lateral, float Longitudinal, float InclinationRad, rg_tire_shape_view& Out) const;
	bool SettleSoftParts(const FVector3f& Force, float Seconds, rg_soft_parts_view& Out) const;
	bool RehearseDashboard(const rg_dashboard_rehearsal& Command, rg_dashboard_screen_view& Out) const;
	bool RehearseWipers(const rg_wiper_rehearsal& Command, rg_wiper_rehearsal_view& Out) const;
	/** Vrai si l'hote a rempli la fixture (0 = pas d'etat de gomme). */
	bool PaintRubberFixture(rg_rubber_profile Profile, void* User, rg_rubber_fixture& Out) const;
	bool PublishWaterFixture(rg_water_fixture& Out) const;
	bool SetRainOverride(float Intensity01) const;
	bool PresentFree(const float CarPosition[3], const float CarRotation[4], double DeltaSeconds, rg_camera_view& Out) const;
	/** Altitude du sol sous Position ; NaN sans echantillon (a verifier par l'appelant). */
	bool GroundHeight(const float Position[3], float& OutHeight) const;
	/** Tirages d'un pavé d'herbe (rg_host_grass_chunk) dans Out, déjà dimensionné au nombre de points du pavé. Faux sans hôte ou sur erreur. */
	bool GrassChunk(int32 CellX, int32 CellZ, TArray<rg_grass_point_view>& Out) const;
	/** Particules de la dernière image (rg_host_particle_spawns, cm et cm/s) dans Out ; rend le nombre copié, 0 sans hôte, négatif en cas d'erreur. */
	int32 CopyParticleSpawns(TArray<rg_particle_spawn>& Out) const;
	/** Oiseaux de la derniere image (rg_host_birds, repere du moteur) dans Out ; capacite lue par view.bird_count ; rend le nombre copie, 0 sans hote ni oiseau, negatif en cas d'erreur. */
	int32 CopyBirds(TArray<rg_bird>& Out) const;
	/** Table d'apparences (rg_host_particle_looks), indexée par genre ; rend le nombre de lignes écrites, 0 sans hôte. */
	int32 CopyParticleLooks(TArray<rg_particle_look>& Out) const;
	/** Écrans de bord : messages de l'habitacle (RG_EVENT_COCKPIT) et pages demandées depuis le dernier appel (vidés ensuite). */
	void TakeDashboardEvents(TArray<FString>& OutMessages, int32& OutPageSteps);
	/** Déplace les points de traces accumulés depuis le dernier appel dans Out (vide ensuite). */
	void TakeSkidPoints(TArray<rg_skid_point>& Out);
	/** Message à l'écran (ARacingHud) : contenu non importé, verrou refusé, session illisible. Vide = aucun. */
	const FString& GetStatusMessage() const { return StatusMessage; }
	void SetStatusMessage(const FString& Message) { StatusMessage = Message; }
	/** Idempotent. */
	void DestroyHost();

	bool HasHost() const { return Host != nullptr; }
	bool IsStarted() const { return bStarted; }

private:
	static void HostLog(int32 Level, const char* Message, void* User);
	static int32 HostIsKeyDown(int32 KeyCode, void* User);
	void FlushLog();
	/** Balais du joueur : géométrie lue sur le modèle et transmise avant le départ (sans elle, l'hôte n'en publie aucun). */
	void SendWiperGeometry();
	struct FOptionStrings;
	void FillOptions(FOptionStrings& Strings, rg_host_options& Options, void* Hwnd, bool bAudio) const;

	FRacingHostApi Api;
	TMap<FString, RacingVehicleScene::FScene> VehicleScenes;
	rg_host* Host = nullptr;
	bool bStarted = false;
	bool bFocused = true;
	bool bKeyboardEnabled = false;
	FString StatusMessage;
	int64 TickCount = 0;
	bool bHasView = false;
	FString Notice;
	double NoticeUntilSeconds = 0.0;
	FString FaultDetail;
	const rg_session_info* SessionInfo = nullptr;
	TArray<rg_trackside_binding> TracksideBindingTable;
	/** Dernier instantane des poses de bord de piste (rg_host_trackside_objects), renouvele a chaque image. */
	TArray<rg_trackside_object> TracksideObjectPoses;
	rg_windscreen_water WindscreenWater = {};
	TUniquePtr<rg_frame_view> View;
	// Points de traces en attente de TakeSkidPoints (plafonnés à 65 536 : les plus anciens sont retirés).
	TArray<rg_skid_point> PendingSkidPoints;
	// Événements des écrans de bord en attente de TakeDashboardEvents (8 messages au plus).
	TArray<FString> PendingCockpitMessages;
	int32 PendingPageSteps = 0;
	// Rappel de journal possible depuis un autre thread : file multi-producteurs, vidée sur le thread du jeu.
	TQueue<TPair<int32, FString>, EQueueMode::Mpsc> LogQueue;
	// Chaînes d'options : valables pendant rg_host_create seulement (copiées par l'hôte).
};
