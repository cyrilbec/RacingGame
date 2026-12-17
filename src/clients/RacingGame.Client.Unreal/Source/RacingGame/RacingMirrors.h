#pragma once

#include "CoreMinimal.h"
#include "Components/ActorComponent.h"
#include "RacingHostApi.h"
#include "RacingMirrors.generated.h"

class UMaterialInstanceDynamic;
class UMaterialInterface;
class USceneCaptureComponent2D;
class USceneComponent;
class UStaticMeshComponent;
class UTextureRenderTarget2D;

/** Décisions pures du plan 130 (contrat-conception.md, section E), testées sans rendu. */
namespace RacingMirrorPlan
{
	/** Capturer ce rétroviseur cette image : premier affichage, ou image due sans rotation déjà servie. */
	inline bool ShouldCapture(bool bShown, bool bDue, bool bRotate, bool bRefreshed)
	{
		return !bShown || (bDue && !(bRotate && bRefreshed));
	}
	/** Petit décor : plus long côté (cm) au plus égal au seuil publié par l'hôte (m). */
	inline bool IsSmallDecor(double LongestCm, double SmallMeters)
	{
		return LongestCm <= SmallMeters * 100.0;
	}
}

/** Un rétroviseur : maillage de la glace (ou de l'écran), sa capture et sa cible. */
USTRUCT()
struct FRacingMirror
{
	GENERATED_BODY()

	UPROPERTY() TObjectPtr<UStaticMeshComponent> Mesh;
	UPROPERTY() TObjectPtr<USceneCaptureComponent2D> Capture;
	UPROPERTY() TObjectPtr<UTextureRenderTarget2D> Target;
	UPROPERTY() TObjectPtr<UMaterialInstanceDynamic> Material;
	UPROPERTY() TArray<TObjectPtr<UMaterialInterface>> Originals;
	bool bCenter = false;    // rétroviseur intérieur (visual.nodes.centerMirror)
	bool bDoor = false;      // rétroviseur de portière
	bool bScreen = false;    // écran de caméra arrière (pas un reflet)
	bool bShown = false;     // M_RgMirror posé
	bool bSized = false;
	bool bLogged = false;
	// Repère local du maillage : centre et axes principaux de la glace (FitPlane du client Godot), demi-dimensions.
	FVector Center = FVector::ZeroVector, U = FVector::RightVector, V = FVector::UpVector, Normal = FVector::ForwardVector;
	double HalfU = 0.0, HalfV = 0.0;
	FVector Corners[8];
};

/** Données d'une image, toutes tirées de l'hôte et des ancrages de la voiture. Repère de la caisse : cm, x avant, y droite. */
struct FRacingMirrorFrame
{
	bool bActive = false;                          // vue intérieure, sans caméra libre ni regard arrière
	FVector EyeWorld = FVector::ZeroVector;        // œil de la caméra
	FVector RestingEyeBody = FVector::ZeroVector;  // œil au repos (DriverEye + siège)
	bool bHasRestingEye = false;
	FVector RearCameraBody = FVector::ZeroVector;  // ancrage de caméra arrière
	rg_mirror_settings4 Settings = {};             // réglages utilisateur de l'hôte : gauche, droit, central, écran
	bool bHasSettings = false;                     // faux : valeurs du véhicule (visual)
};

/**
 * Rétroviseurs réels (plan 53, contrat-habitacle.md, « Rétroviseurs »), portage du client Godot. Un miroir par maillage
 * sous visual.nodes.centerMirror / sideMirrors / rearCameraScreen. Reflet : capture à l'œil symétrique par rapport au plan de la glace,
 * tronc de vue décentré dont le plan proche est la glace ; M_RgMirror reprojette l'image sur le maillage (retournement implicite).
 * Écran : caméra à l'arrière de la voiture, voiture du joueur cachée.
 * La visée des reflets est celle de Godot (la normale des maillages montre le ciel ou les tribunes). -rgmirrors=0 les coupe.
 */
UCLASS()
class RACINGGAME_API URacingMirrors : public UActorComponent
{
	GENERATED_BODY()

public:
	/** Construit les miroirs ; FindNode cherche par nom court (dernier segment du chemin). Rend leur nombre. */
	int32 Build(const rg_vehicle_visual_info& Visual, TFunctionRef<USceneComponent*(const FString&)> FindNode);
	/** Une image : place et déclenche les captures, ou rend les matériaux du modèle si inactif. */
	void Present(const FRacingMirrorFrame& Frame);

private:
	void AddHolder(USceneComponent* Holder, bool bCenter, bool bDoor, bool bScreen);
	void ConfigureCapture(USceneCaptureComponent2D& Capture) const;
	FIntPoint TargetSize(const FRacingMirror& Mirror, double Aspect) const;
	void Show(FRacingMirror& Mirror, bool bOn);
	bool UpdateReflection(FRacingMirror& Mirror, const FRacingMirrorFrame& Frame);
	bool UpdateScreen(FRacingMirror& Mirror, const FRacingMirrorFrame& Frame);
	void HideInCaptures();

	UPROPERTY() TArray<FRacingMirror> Mirrors;
	UPROPERTY() TObjectPtr<UMaterialInterface> Master;
	float CenterYawDeg = 0.f, CenterPitchDeg = 0.f;   // réglage du véhicule, remplacé par view.view.mirrors quand l'hôte les publie
	/** Visée (lacet, tangage, deg) réglée par l'utilisateur pour un miroir : 0 gauche, 1 droit, 2 central, 3 écran. */
	void AimOf(const FRacingMirror& Mirror, double CenterBodyY, const FRacingMirrorFrame& Frame, double& Yaw, double& Pitch) const;
	int32 Quality = 4;
	int32 ResolutionPercent = 100;
	int32 NextMirror = 0;
	bool bRotate = true;
	bool bEnabled = true;
	bool bHidden = false;
	int32 SmallCount = 0;   // petits décors masqués dans les captures (journal RG_MIRROR)
};
