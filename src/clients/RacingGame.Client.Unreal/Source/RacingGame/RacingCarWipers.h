#pragma once

#include "CoreMinimal.h"
#include "RacingHostApi.h"

class USceneComponent;
namespace RacingTscn { struct FScene; }

/**
 * Balais d'essuie-glace de la voiture (plan 51, contrat-effets.md, « Balais ») : portage de VehicleWiper (Godot).
 * Chaque balai tourne autour de la broche de son marqueur puis se lève autour de sa charnière, d'après rg_wipers_view.
 * Les composants appartiennent au pawn.
 */
class FRacingCarWipers
{
public:
	/**
	 * Balais de visual.wipers. Marqueur : frère du balai dans model.tscn ; broche : axe Y de son enfant « Axis », sinon du marqueur.
	 * Aucun balai (journalisé) si l'un d'eux ne trouve pas son nœud ou son marqueur. Model : parent des nœuds racines du GLB.
	 */
	void Create(const rg_vehicle_visual_info* Visual, const RacingTscn::FScene& Scene, const USceneComponent* Model,
		TFunctionRef<USceneComponent*(const FString&)> FindNode);

	/** Pose publiée ; balai laissé à la pose modélisée tant que l'hôte n'en publie pas. */
	void Present(const rg_wipers_view& View);

	/** Forçage de capture : part du balayage, de 0 (angle de repos) à 1 (fin de course) ; NaN = pose publiée. */
	void SetForcedSweep(float Fraction) { ForcedSweep = Fraction; }

	int32 Num() const { return Blades.Num(); }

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
