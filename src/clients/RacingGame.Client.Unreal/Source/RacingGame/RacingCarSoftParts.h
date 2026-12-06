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
	/** Torse : view.driver (hôte, déjà à l'intensité réglée) ; filet : intégré ici. Pose les paramètres ; Model : composant du modèle importé. */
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

	FVector3f TorsoIso = FVector3f::ZeroVector;   // déplacement du torse publié (view.driver), ISO m
	FRacingWindowNet NetMotion;
	TArray<TWeakObjectPtr<UMaterialInstanceDynamic>> Harness, Net;
	double ModelCmPerMeter = 100.0;
	FVector HarnessWorld = FVector::ZeroVector, NetWorld = FVector::ZeroVector;
};

class UStaticMeshComponent;

/**
 * Peluche du rétroviseur central : portage de VehicleKeychain.Present (Godot). L'état du pendule vient de view.keychain (calculé par
 * l'hôte, KeychainPendulumDynamics) : le client pose la peluche (orientée selon la ficelle, tordue et écrasée par les contacts) et
 * six segments de ficelle, courbés par le mou. Repère du modèle importé (cm) ; le pivot est celui du marqueur « Keychain » publié par la
 * description du véhicule. Les maillages viennent de keychain.json (tools/unreal/import_content.py, import_keychain).
 */
class RACINGGAME_API FRacingCarKeychain
{
public:
	static constexpr int32 StringSegments = 6;

	/** Poses calculées, relatives au pivot (repère du modèle importé, cm). */
	struct FPose
	{
		FTransform Plush;
		FTransform Segment[StringSegments];
		bool bSegment[StringSegments] = {};
	};

	/**
	 * Pose de la peluche et de la ficelle pour un état publié. CmPerMeter : cm du repère du modèle par mètre (100 / facteur du
	 * normaliseur) ; LoopToCenterM : distance de la boucle au centre de la peluche (m, 0 si elle dépasse 80 % de la ficelle).
	 */
	static void Compute(const rg_keychain_view& View, double CmPerMeter, float LoopToCenterM, FPose& Out);

	/** Peluche et ficelle sous Model ; PivotGodotM : marqueur « Keychain » (repère Godot, m) ; OriginCm : origine du modèle normalisé dans le repère importé ; faux (journalisé) sans maillage. */
	bool Create(UObject* Outer, USceneComponent* Model, const FString& VehicleId, const FVector& PivotGodotM, const FVector& OriginCm, double CmPerMeter);
	void Present(const rg_keychain_view& View);
	int32 NumPlushMeshes() const { return Plush.Num(); }
	/** Dernière pose posée (essais). */
	const FPose& LastPose() const { return Last; }

private:
	TArray<TWeakObjectPtr<UStaticMeshComponent>> Plush;
	TWeakObjectPtr<USceneComponent> PlushNode;
	TWeakObjectPtr<UStaticMeshComponent> Segments[StringSegments];
	FVector PivotCm = FVector::ZeroVector;
	double CmPerMeter = 100.0;
	float LoopToCenterM = 0.f;
	FPose Last;
};
