#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Pawn.h"
#include "RacingCarSurface.h"
#include "RacingCarWaterFilm.h"
#include "RacingHostApi.h"
#include "RacingCarPawn.generated.h"

class UCameraComponent;
class UMaterialInstanceDynamic;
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

	/** Hôte à utiliser (sinon celui de la GameInstance au BeginPlay). */
	void BindHost(URacingHostSubsystem* InHost) { HostSubsystem = InHost; }
	/** Faux : le pawn ne tique pas l'hôte (tests, qui appellent Present eux-mêmes). */
	void SetDriveFromHost(bool bDrive) { bDriveFromHost = bDrive; }

	/** Construit les composants depuis nodes.json et la session de l'hôte. Faux (journalisé) en cas d'échec. */
	bool BuildCar(const rg_session_info& Session);

	/** Applique une image : caisse, roues, caméra. */
	void Present(const rg_frame_view& View, float Dt);

	/** Pose et champ vertical forcés (mode capture) : Present ne pose plus la caméra de l'hôte. */
	void SetCameraOverride(const FVector& Location, const FRotator& Rotation, float VerticalFovDeg);
	void ClearCameraOverride();
	/** Forçages de capture : température des quatre disques (°C) et saleté (0-1) ; NaN = pas de forçage. */
	void SetSurfaceOverrides(float DiscTempC, float Dirt);

	bool IsBuilt() const { return bBuilt; }
	/** Boîte de la carrosserie sans pluie (repère de la caisse, cm), celle de VehicleView.RainRejectBox (Godot). */
	void GetRainRejectBox(FVector& Center, FVector& HalfExtent) const;
	/** Centre de roue (monde, cm) de la roue 0..3 (AvG, AvD, ArG, ArD), d'après les composants. */
	FVector GetWheelCenter(int32 Wheel) const;
	float GetWheelRadiusCm() const { return WheelRadiusCm; }
	float GetSpeedKmh() const { return SpeedKmh; }
	int64 GetLastTick() const { return LastTick; }

private:
	void ApplyCamera(const FVector& Location, const FQuat& Rotation, float VerticalFovDeg);
	void ApplyLayout(const FVector& CenterOfMassM);
	void OnApplicationActivation(const bool bActive);
	/** Remplace les matériaux à maître de voiture (M_RgCar*) par des instances dynamiques ; un disque par roue. */
	void CreateSurfaceMaterials();
	void PushSurfaceState();

	UPROPERTY() TObjectPtr<USceneComponent> Body;
	UPROPERTY() TObjectPtr<USceneComponent> Model;
	UPROPERTY() TObjectPtr<UCameraComponent> Camera;
	UPROPERTY() TArray<TObjectPtr<USceneComponent>> NodeComponents;
	UPROPERTY() TObjectPtr<USceneComponent> Hub[4];
	UPROPERTY() TObjectPtr<USceneComponent> Steering[4];
	UPROPERTY() TObjectPtr<USceneComponent> Spin[4];

	UPROPERTY() TObjectPtr<URacingHostSubsystem> HostSubsystem;

	// Instances dynamiques par destinataire de l'état de surface (comme VehicleSurfaceMaterials côté Godot).
	UPROPERTY() TArray<TObjectPtr<UMaterialInstanceDynamic>> BodyMaterials;   // peinture, carbone, métal, habillage, verre
	UPROPERTY() TArray<TObjectPtr<UMaterialInstanceDynamic>> RimMaterials;
	UPROPERTY() TArray<TObjectPtr<UMaterialInstanceDynamic>> DiscMaterials;
	TArray<int32> DiscWheels;   // roue de chaque entrée de DiscMaterials

	FRacingCarSurfaceState Surface;
	UPROPERTY() FRacingCarWaterFilm WaterFilm;
	float ForcedDiscTempC = NAN, ForcedDirt = NAN;

	bool bCameraOverride = false;
	bool bDriveFromHost = true;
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

	float SpeedKmh = 0.f;
	int64 LastTick = 0;
	bool bFocused = true;
	TBitArray<> KeyState;
	bool bRightDown = false;
	bool bMiddleDown = false;
	FDelegateHandle ActivationHandle;
};
