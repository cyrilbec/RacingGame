#pragma once

#include "CoreMinimal.h"
#include "RacingHostApi.h"

class UMaterialInstanceDynamic;
class UStaticMeshComponent;
class USceneComponent;

/**
 * Mouvement passif de la tête et du torse du pilote : portage de RacingGame.Host.Presentation.DriverBodyDynamics (mêmes
 * constantes). Axes du modèle Godot : +X droite, +Y haut, +Z arrière ; entrée : force spécifique (m/s²), sortie en mètres.
 */
struct RACINGGAME_API FRacingDriverBody
{
	void Reset();
	void Step(float DeltaSeconds, const FVector3f& SpecificForce);
	FVector3f HeadOffset() const { return Head; }
	FVector3f TorsoOffset() const { return Head * 0.6f; }

private:
	FVector3f Head = FVector3f::ZeroVector, Velocity = FVector3f::ZeroVector;
};

/** Mouvement passif du filet de vitre : portage de RacingGame.Host.Presentation.WindowNetDynamics (mêmes constantes et axes). */
struct RACINGGAME_API FRacingWindowNet
{
	void Reset();
	void Step(float DeltaSeconds, const FVector3f& SpecificForce);
	FVector3f CenterOffset() const { return Center; }
	float Ripple() const { return RippleM; }

private:
	FVector3f Center = FVector3f::ZeroVector, Velocity = FVector3f::ZeroVector, PreviousDynamic = FVector3f::ZeroVector;
	float RippleM = 0.f, RippleVelocity = 0.f;
	bool bHasPrevious = false;
};

/**
 * Harnais (visual.nodes.harness) et filet de vitre (visual.nodes.windowNet) : portage de VehicleHarness et VehicleWindowNet
 * (Godot). Chaque pièce reçoit une instance de M_RgCarTrimSoft (garniture + déplacement des sommets, build_soft de
 * rg_car_materials.py) ; les maillages appartiennent au pawn. L'intensité utilisateur des mouvements de vue vaut 1
 * (non publiée par le contrat natif).
 */
class RACINGGAME_API FRacingCarSoftParts
{
public:
	/**
	 * Pièces sous Root (compris) : remplace leurs matériaux M_RgCarTrim par des instances déformables, ajoutées à la liste
	 * (Body ou Cabin) qui contenait l'instance remplacée. Factor : facteur de VehicleModelNormalizer (mètres Godot par mètre importé).
	 */
	void Create(UObject* Outer, USceneComponent* Root, bool bNet, double Factor,
		TArray<TObjectPtr<UMaterialInstanceDynamic>>& Body, TArray<TObjectPtr<UMaterialInstanceDynamic>>& Cabin);
	/** Intègre le mouvement sur l'image (si le mouvement publié est valide) et pose les paramètres ; Model : composant du modèle importé. */
	void Present(const rg_frame_view& View, float Dt, const FTransform& Model);
	/** Retour au repos (nouveau départ). */
	void Reset(const FTransform& Model);

	/** Force spécifique publiée (ISO : x avant, y gauche, z haut) dans les axes du modèle Godot. */
	static FVector3f ForceInModel(const rg_vec3& Iso) { return FVector3f(-Iso.y, Iso.z, -Iso.x); }

	int32 NumHarness() const { return Harness.Num(); }
	int32 NumNet() const { return Net.Num(); }
	/** Dernier déplacement posé (monde, cm) sur le harnais et au milieu du filet. */
	FVector HarnessWorldOffset() const { return HarnessWorld; }
	FVector NetWorldOffset() const { return NetWorld; }

private:
	void Push(const FTransform& Model);

	FRacingDriverBody Driver;
	FRacingWindowNet NetMotion;
	TArray<TWeakObjectPtr<UMaterialInstanceDynamic>> Harness, Net;
	double ModelCmPerMeter = 100.0;
	FVector HarnessWorld = FVector::ZeroVector, NetWorld = FVector::ZeroVector;
};
