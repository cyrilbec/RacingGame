#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Pawn.h"
#include "RacingCarLamps.h"
#include "RacingCarSoftParts.h"
#include "RacingCarSurface.h"
#include "RacingCarTires.h"
#include "RacingCarWaterFilm.h"
#include "RacingCarWipers.h"
#include "RacingExhaustHaze.h"
#include "RacingHostApi.h"
#include "RacingWindscreen.h"
#include "RacingVehicleScene.h"
#include "RacingCarPawn.generated.h"

class ARacingEnvironment;
class UCameraComponent;
class UMaterialInstanceDynamic;
class URacingCarDamage;
class URacingDashboard;
class URacingMirrors;
class URacingReplayCameras;
class URacingHostSubsystem;

/**
 * Voiture du client Unreal : construite depuis nodes.json, posée et animée par l'image de l'hôte.
 * Même composition que VehicleView (Godot) : caisse (centre de masse) > modèle ; moyeu > braquage/carrossage > rotation de la roue.
 * Les valeurs publiées avec engine = 1 sont déjà dans le repère Unreal (cm) : aucune conversion d'axes ici.
 */
UCLASS()
class RACINGGAME_API ARacingCarPawn : public APawn
{
	GENERATED_BODY()

public:
	ARacingCarPawn();

	virtual void BeginPlay() override;
	virtual void EndPlay(const EEndPlayReason::Type EndPlayReason) override;
	virtual void Tick(float DeltaSeconds) override;

	/**
	 * Géométrie des balais du joueur lue sur le modèle (nodes.json, maillages importés, description de scène du véhicule), sans
	 * voiture construite : l'hôte la prend avant son départ. Faux si le véhicule n'a pas de balais ou si le modèle ne les place pas (journalisé).
	 */
	static bool ReadWiperGeometry(const rg_vehicle_info& Vehicle, const rg_vehicle_visual_info& Visual, const RacingVehicleScene::FScene& Scene, rg_wiper_geometry& Out);

	/** Hôte à utiliser (sinon celui de la GameInstance au BeginPlay). */
	void BindHost(URacingHostSubsystem* InHost) { HostSubsystem = InHost; }
	/** Faux : le pawn ne tique pas l'hôte (tests, qui appellent Present eux-mêmes). */
	void SetDriveFromHost(bool bDrive) { bDriveFromHost = bDrive; }

	/** Construit les composants depuis nodes.json et la session de l'hôte. Faux (journalisé) en cas d'échec. */
	bool BuildCar(const rg_session_info& Session);

	/**
	 * Rendu hors ligne (-rgreplayrender=) : la voiture n'avance plus l'hôte d'elle-même. La prochaine image moteur l'avance
	 * de Seconds (0 : image présentée sans avancer) ; sans demande, ni avance ni présentation.
	 */
	void RequestHostStep(float Seconds) { PendingHostStep = Seconds; }
	/** Caméras de rejeu (-rgreplaycams=1 ou rendu hors ligne) ; nul sinon. */
	URacingReplayCameras* GetReplayCameras() const { return ReplayCameras; }

	/** Applique une image : caisse, roues, caméra. */
	void Present(const rg_frame_view& View, float Dt);

	/** Caméra libre (ChaseCamera.Free.cs) : état publié par l'hôte, jamais calculé ici. */
	bool FreeCameraActive() const { return bFreeActive; }
	bool FreeCameraFlying() const { return bFreeFlying; }
	float FreeCameraDistanceMeters() const { return FreeDistanceMeters; }
	float FreeCameraElevationDegrees() const { return FreeElevationDegrees; }
	FVector FreeCameraPivot() const { return FreePivot; }
	/** Bascule la caméra libre (opération de l'hôte). */
	void ToggleFreeCamera();
	/** Replace la caméra libre sur la pose 3/4 avant par défaut. */
	void ResetFreeCamera();

	/** Pose et champ vertical forcés (mode capture) : Present ne pose plus la caméra de l'hôte. */
	void SetCameraOverride(const FVector& Location, const FRotator& Rotation, float VerticalFovDeg);
	void ClearCameraOverride();
	/**
	 * Mode capture, vue « retro » : a chaque image, camera a la position publiee par l'hote, dirigee sur le retroviseur central
	 * (visual.nodes.centerMirror), champ vertical donne ; annule par Set/ClearCameraOverride. Faux sans retroviseur central.
	 */
	bool SetCenterMirrorView(float VerticalFovDeg);
	/** Boite (monde, cm) des maillages du retroviseur central ; faux si le modele n'en a pas. */
	bool GetCenterMirrorBox(FBox& Out) const;
	/** Forçages de capture : température des quatre disques (°C) et saleté (0-1) ; NaN = pas de forçage. */
	void SetSurfaceOverrides(float DiscTempC, float Dirt);
	/** Forçage de capture des balais : part du balayage 0-1 ; NaN = pose publiée par l'hôte. */
	void SetWiperOverride(float SweepFraction) { Wipers.SetForcedSweep(SweepFraction); }
	/** Forçages de capture des dégâts : poids 0-1 de toutes les zones, détachement (>= 0,5) ; NaN = pas de forçage. */
	void SetDamageOverride(float Weight, float Detach);

	bool IsBuilt() const { return bBuilt; }
	/** Hauteur hors tout (cm) : sol sous les roues au repos -> haut de la carrosserie ; 130 sans modèle. */
	float GetHeightCm() const;
	/** Le modèle a un œil de pilote (marqueur DriverEye de la scène du modèle) : vue intérieure offerte par l'hôte. */
	bool HasInterior() const { return bHasEye; }
	/** Ancrages de caméra transmis à l'hôte (rg_host_set_anchors), ISO 8855, m, repère de la caisse. */
	const rg_camera_anchors& GetAnchors() const { return Anchors; }
	/** Boîte de la caisse (rg_host_set_body_bounds), ISO 8855, m, repère de la voiture ; faux sans maillage de carrosserie. */
	bool GetBodyBoundsIso(rg_vec3& Min, rg_vec3& Max) const { Min = BodyMinIso; Max = BodyMaxIso; return BodyBoxModelCm.IsValid != 0; }
	/** Balais construits sur le modèle (0 : véhicule sans balais ou modèle incomplet). */
	int32 GetWiperCount() const { return Wipers.Num(); }
	/** Pose relative du nœud du balai Index (essais). */
	FTransform GetWiperPose(int32 Index) const { return Wipers.Pose(Index); }
	/** Harnais et filet déformables. */
	const FRacingCarSoftParts& GetSoftParts() const { return SoftParts; }
	/** Pneus déformés et peluche du rétroviseur (essais). */
	const FRacingCarTires& GetTires() const { return Tires; }
	const FRacingCarKeychain& GetKeychain() const { return Keychain; }
	/** Boîte de la carrosserie sans pluie (repère de la caisse, cm), celle de VehicleView.RainRejectBox (Godot). */
	void GetRainRejectBox(FVector& Center, FVector& HalfExtent) const;
	/** Centre de roue (monde, cm) de la roue 0..3 (AvG, AvD, ArG, ArD), d'après les composants. */
	FVector GetWheelCenter(int32 Wheel) const;
	float GetWheelRadiusCm() const { return WheelRadiusCm; }
	float GetCenterOfMassHeightCm() const { return static_cast<float>(CenterOfMassM.Z * 100.0); }
	float GetSpeedKmh() const { return SpeedKmh; }
	int64 GetLastTick() const { return LastTick; }

private:
	void ApplyCamera(const FVector& Location, const FQuat& Rotation, float VerticalFovDeg);
	void ApplyLayout(const FVector& CenterOfMassM);
	/** Ancrages de VehicleView (Godot) recalculés pour la pose courante du modèle ; transmis à l'hôte au tick suivant. */
	void UpdateAnchors();
	void OnApplicationActivation(const bool bActive);
	/**
	 * Remplace les matériaux à maître de voiture (M_RgCar*) par des instances dynamiques ; un disque par roue. Les pièces sous
	 * CabinRoots (visual.nodes.cabin) ont leurs propres instances, qui reçoivent l'ambiance de l'habitacle (visual.cabinLighting).
	 */
	void CreateSurfaceMaterials(const TSet<const USceneComponent*>& CabinRoots, const rg_vehicle_visual_info* Visual);
	void PushSurfaceState();
	/** Rétroviseurs : actifs en vue intérieure de l'hôte, sans caméra libre, regard arrière ni pose forcée. */
	void PushHeadMotion(const rg_driver_motion_view& Driver);
	void PresentMirrors(const rg_frame_view& View);
	/** Écrans de bord : valeurs de l'image et événements de l'hôte ; redessinés en vue intérieure. */
	void PresentDashboard(const rg_frame_view& View);
	void PresentFreeCamera(const rg_camera_view& CameraView);
	/** Harnais (visual.nodes.harness) et filet (visual.nodes.windowNet). */
	void CreateSoftParts(const rg_vehicle_visual_info* Visual, double Factor, TFunctionRef<USceneComponent*(const FString&)> FindNode);
	/** Pneus déformés (tireDeformation) et peluche (keychain) de la description du véhicule ; Origin : origine du modèle normalisé (cm). */
	void CreateTiresAndKeychain(const RacingVehicleScene::FScene& Scene, const FString& VehicleId, double Factor, const FVector& Origin,
		TFunctionRef<USceneComponent*(const FString&)> FindNode);
	/** Boite du retroviseur central et plan de la vitre, mesures sur le modele comme VehicleKeychain.Create (Godot) : pivot = marqueur Keychain de la scène du modèle. */
	void MeasureKeychainContacts(const rg_vehicle_visual_info* Visual, double Factor, const FVector& OriginCm, const FVector& PivotModelCm,
		TFunctionRef<USceneComponent*(const FString&)> FindNode);
	/** Vitre du pare-brise (visual.nodes.windshield) et ses gouttes. */
	void CreateWindscreen(const rg_vehicle_visual_info* Visual, double Factor, const FVector& OriginCm,
		TFunctionRef<USceneComponent*(const FString&)> FindNode);

	UPROPERTY() TObjectPtr<USceneComponent> Body;
	UPROPERTY() TObjectPtr<USceneComponent> Model;
	UPROPERTY() TObjectPtr<UCameraComponent> Camera;
	UPROPERTY() TObjectPtr<USceneComponent> CenterMirrorNode;
	/** Crée le pivot du volant de la scène du modèle et y rattache le groupe de maillages, sans le déplacer. */
	void AttachSteeringWheel(USceneComponent& Group, const RacingVehicleScene::FXform& Pivot, const FVector& PivotModelCm);
	/** Pivot du volant et sa rotation de repos, sauvegardée à la construction ; nul si absent. */
	UPROPERTY() TObjectPtr<USceneComponent> SteeringWheelNode;
	FQuat SteeringWheelRest = FQuat::Identity;
	UPROPERTY() TObjectPtr<URacingMirrors> Mirrors;
	/** Air chaud du point Exhaust de la scène du modèle ; nul sans point, réglage coupé ou matériau absent. */
	UPROPERTY() TObjectPtr<URacingExhaustHaze> ExhaustHaze;
	UPROPERTY() TObjectPtr<URacingDashboard> Dashboard;
	/** Dégâts visibles (cibles dmg_<zone>, pièces détachables) ; nul si le véhicule n'a pas de zones de dégâts. */
	UPROPERTY() TObjectPtr<URacingCarDamage> Damage;
	/** Caméras de rejeu (-rgreplaycams=1) ; nul sinon. */
	UPROPERTY() TObjectPtr<URacingReplayCameras> ReplayCameras;
	/** Environnement de la scène (profondeur de champ, plan 85) : cherché une fois. */
	TWeakObjectPtr<ARacingEnvironment> DofEnvironment;
	bool bDofEnvironmentSearched = false;
	/** Ancrage de caméra arrière, repère de la caisse (cm). */
	FVector RearCameraBodyCm = FVector::ZeroVector;
	/** Position du modèle au centre de masse du démarrage, celui des ancres publiées par l'hôte (cm). */
	FVector AnchorModelCm = FVector::ZeroVector;
	/** Champ vertical de la vue « retro » (0 : inactive). */
	float MirrorViewFovDeg = 0.f;
	UPROPERTY() TArray<TObjectPtr<USceneComponent>> NodeComponents;
	UPROPERTY() TObjectPtr<USceneComponent> Hub[4];
	UPROPERTY() TObjectPtr<USceneComponent> Steering[4];
	UPROPERTY() TObjectPtr<USceneComponent> Spin[4];

	UPROPERTY() TObjectPtr<URacingHostSubsystem> HostSubsystem;

	// Instances dynamiques par destinataire de l'état de surface (comme VehicleSurfaceMaterials côté Godot).
	UPROPERTY() TArray<TObjectPtr<UMaterialInstanceDynamic>> BodyMaterials;   // peinture, carbone, métal, habillage, verre
	UPROPERTY() TArray<TObjectPtr<UMaterialInstanceDynamic>> CabinMaterials;   // pièces de visual.nodes.cabin : saleté, sans eau
	UPROPERTY() TArray<TObjectPtr<UMaterialInstanceDynamic>> RimMaterials;
	UPROPERTY() TArray<TObjectPtr<UMaterialInstanceDynamic>> DiscMaterials;
	TArray<int32> DiscWheels;   // roue de chaque entrée de DiscMaterials
	int32 CabinMaterialCount = 0;   // instances d'habitacle (dans BodyMaterials)

	FRacingCarSurfaceState Surface;
	UPROPERTY() FRacingCarWaterFilm WaterFilm;
	float ForcedDiscTempC = NAN, ForcedDirt = NAN;
	FRacingCarWipers Wipers;
	FRacingCarSoftParts SoftParts;
	FRacingCarKeychain Keychain;
	/** Phares, feux et lentilles de nuit (plan 89) ; sans effet sans bloc lamps. */
	FRacingCarLamps Lamps;
	FRacingCarTires Tires;
	/** Géométrie des pneus envoyée à l'hôte (une fois, à la première image après la mise en place). */
	bool bTireGeometrySent = false;
	UPROPERTY() FRacingWindscreen Windscreen;

	bool bCameraOverride = false;
	bool bDriveFromHost = true;
	/** Avance de l'hôte commandée par RequestHostStep (rendu hors ligne) ; PendingHostStep < 0 : aucune demande. */
	bool bStepOnRequest = false;
	float PendingHostStep = -1.f;
	bool bBuilt = false;
	bool bLayoutApplied = false;
	bool bSagKnown = false;

	// Caractéristiques de rg_vehicle_info (mètres).
	float WheelRadiusM = 0.35f, FrontTrackM = 1.6f, RearTrackM = 1.6f, WheelbaseM = 2.7f;
	float WheelRadiusCm = 35.f;
	float StaticSagM = 0.f;
	// Modèle importé : centre des essieux et échelles (cm).
	FVector2D ModelAxleMidpointCm = FVector2D::ZeroVector;   // (avant, droite)
	FVector2D ModelScale = FVector2D(1.0, 1.0);                // (longueur, voie)
	FVector CenterOfMassM = FVector::ZeroVector;
	FVector WheelRestCm[4];
	float SpinRad[4] = { 0, 0, 0, 0 };

	// Ancrages, repère du modèle importé (cm, avant l'échelle de ApplyLayout) : œil, carrosserie sans roues, rétroviseurs (G, D).
	FVector EyeModelCm = FVector::ZeroVector;
	FBox BodyBoxModelCm = FBox(ForceInit);
	FVector MirrorModelCm[2] = { FVector::ZeroVector, FVector::ZeroVector };
	bool bHasEye = false;
	bool bHasMirrors = false;
	rg_camera_anchors Anchors = {};
	bool bAnchorsDirty = false;
	rg_vec3 BodyMinIso = {}, BodyMaxIso = {};
	bool bBodyBoundsDirty = false;
	/** Volumes de contact de la peluche (repere du modele de Godot, m, relatifs au pivot) envoyes a l'hote (rg_host_set_keychain_contacts). */
	float KeychainBoxMin[3] = {}, KeychainBoxMax[3] = {}, KeychainGlassPoint[3] = {}, KeychainGlassNormal[3] = {};
	bool bKeychainBox = false, bKeychainGlass = false, bKeychainContactsDirty = false;

	float SpeedKmh = 0.f;
	int64 LastTick = 0;
	bool bFocused = true;
	TBitArray<> KeyState;
	bool bRightDown = false;
	bool bMiddleDown = false;
	bool bFreeActive = false, bFreeFlying = false, bMouseCaptured = false;
	float FreeDistanceMeters = 0.f, FreeElevationDegrees = 0.f;
	FVector FreePivot = FVector::ZeroVector;
	FDelegateHandle ActivationHandle;
};
