#pragma once

#include "CoreMinimal.h"
#include "RacingHostApi.h"

class USceneComponent;
#include "RacingVehicleScene.h"

/**
 * Balais d'essuie-glace de la voiture (plan 51, contrat-effets.md, « Balais ») : portage de VehicleWiper (Godot).
 * Chaque balai tourne autour de la broche de son marqueur puis se lève autour de sa charnière, d'après rg_wipers_view.
 * Les composants appartiennent au pawn.
 */
class FRacingCarWipers
{
public:
	/**
	 * Géométrie à transmettre à l'hôte (rg_host_set_wiper_geometry), comme VehicleWiper.ResolveGeometry : vitre et broche de
	 * chaque marqueur, moteur, en ISO 8855 (m) depuis le milieu des essieux au sol. Factor et OriginCm : repère de
	 * VehicleModelNormalizer (p importé = repère Godot de la racine ramené par ce facteur et cette origine) ; NodeToModel :
	 * pose d'un nœud du GLB dans le repère du modèle importé. Faux (journalisé) si un marqueur ou un pivot de roue manque.
	 */
	static bool ReadGeometry(const rg_vehicle_visual_info& Visual, const RacingVehicleScene::FScene& Scene, double Factor, const FVector& OriginCm,
		TFunctionRef<bool(const FString&, FTransform&)> NodeToModel, rg_wiper_geometry& Out);

	/**
	 * Balais de visual.wipers. Marqueur : frère du balai dans la scène du modèle ; broche : axe Y de son enfant « Axis », sinon du marqueur.
	 * Aucun balai (journalisé) si l'un d'eux ne trouve pas son nœud ou son marqueur. Model : parent des nœuds racines du GLB.
	 */
	void Create(const rg_vehicle_visual_info* Visual, const RacingVehicleScene::FScene& Scene, const USceneComponent* Model,
		TFunctionRef<USceneComponent*(const FString&)> FindNode);

	/** Pose publiée ; balai laissé à la pose modélisée tant que l'hôte n'en publie pas. */
	void Present(const rg_wipers_view& View);

	/** Forçage de capture : part du balayage, de 0 (angle de repos) à 1 (fin de course) ; NaN = pose publiée. */
	void SetForcedSweep(float Fraction) { ForcedSweep = Fraction; }

	int32 Num() const { return Blades.Num(); }
	/**
	 * Broche du balai et directions du bras à 0 et 0,1 rad (VehicleWiper.ArmDirection, unitaires avant le passage au repère de Model),
	 * dans le repère du modèle importé. Faux hors bornes.
	 */
	bool BladeInModel(int32 Index, const USceneComponent* Model, FVector& Pivot, FVector& Arm0, FVector& Arm1) const;
	/** Pose relative du nœud du balai ; identité hors bornes. */
	FTransform Pose(int32 Index) const;

private:
	struct FBlade
	{
		USceneComponent* Node = nullptr;
		FTransform Spindle;   // repère de la broche dans le parent du balai (Z = broche)
		FTransform Rest;      // pose modélisée du nœud
		float RestRad = 0.f, SweepRad = 0.f;
		float ArmRad = 0.f;   // angle du bras modélisé autour de la broche
	};

	TArray<FBlade> Blades;
	float ForcedSweep = NAN;
};
