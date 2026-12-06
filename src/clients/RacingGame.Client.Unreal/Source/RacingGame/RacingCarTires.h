#pragma once

#include "CoreMinimal.h"
#include "RacingHostApi.h"

class UMaterialInstanceDynamic;
class UStaticMeshComponent;
class USceneComponent;

/**
 * Déformation visuelle des quatre pneus : portage de VehicleTireDeformation (Godot). Le client applique la forme publiée par l'hôte
 * (view.tyres.shapes) et mesure chaque pneu sur son maillage pour la lui rendre (rg_host_set_tire_geometry) ; il ne calcule pas la forme.
 * Les emplacements de matériau des pneus reçoivent chacun une instance de M_RgCarTire (déplacement des sommets, build_tire de
 * rg_car_materials.py) ; les paramètres sont en unités locales du maillage. Interrupteur : variable de console rg.TireDeformation (1 par défaut).
 */
class RACINGGAME_API FRacingCarTires
{
public:
	/** Mesure d'un pneu sur ses sommets (a axial, f avant, d bas ; mètres) : mêmes règles que TireVisualGeometry.TryMeasure. */
	static bool TryMeasure(TArrayView<const FVector3f> PointsAfd, float& Outer, float& Rim, float& Half);

	/**
	 * Convertit une forme (mètres, repère de roue) en paramètres de matériau pour un maillage : Axle, Ahead, Below unitaires et
	 * LocalPerMeter (unités locales par mètre) dans l'espace local du maillage. Faux si l'échelle n'est pas uniforme (écart > 1 %),
	 * comme VehicleTireDeformation.Apply : le pneu n'est alors pas déformé.
	 */
	static bool WheelFrameInMesh(const FTransform& MeshWorld, const FVector& WorldLeft, const FVector& WorldForward, const FVector& WorldDown,
		FVector& Axle, FVector& Ahead, FVector& Below, double& LocalPerMeter);

	/** Interrupteur d'effet (rg.TireDeformation). */
	static bool EffectOn();

	/** Maillages sous Root (compris) du pneu de la roue : leurs matériaux deviennent des instances de M_RgCarTire. Rien sans le maître. */
	void Create(UObject* Outer, int32 Wheel, USceneComponent* Root);
	/**
	 * Mesure le pneu de la roue dans le repère de la roue (Steering : origine au moyeu, X avant, Y droite, Z haut) au repos.
	 * Vrai et géométrie en mètres si le pneu est mesurable ; il est alors déformé.
	 */
	bool Measure(int32 Wheel, const USceneComponent& Steering, float& Outer, float& Rim, float& Half);
	/** Pose les paramètres des quatre pneus depuis l'image (formes, usure, température). Steering : repère de chaque roue. */
	void Present(const rg_tyres_view& Tyres, USceneComponent* const* Steering);
	/** Pneus au repos (nouveau départ). */
	void Reset();

	int32 NumMeshes(int32 Wheel) const { return (uint32)Wheel < 4u ? Tires[Wheel].Meshes.Num() : 0; }
	bool IsActive(int32 Wheel) const { return (uint32)Wheel < 4u && Tires[Wheel].bActive; }
	/** Derniers paramètres posés sur le premier maillage de la roue (essais) : forme et contrôle. */
	FLinearColor LastShape(int32 Wheel) const { return (uint32)Wheel < 4u ? Tires[Wheel].LastShape : FLinearColor::Black; }
	FLinearColor LastControl(int32 Wheel) const { return (uint32)Wheel < 4u ? Tires[Wheel].LastControl : FLinearColor::Black; }

private:
	struct FTireMesh
	{
		TWeakObjectPtr<UStaticMeshComponent> Mesh;
		TArray<TWeakObjectPtr<UMaterialInstanceDynamic>> Materials;
	};
	struct FTire
	{
		TArray<FTireMesh> Meshes;
		bool bActive = false;
		bool bScaleWarned = false;
		float Outer = 0.f, Half = 0.f;
		FLinearColor LastShape = FLinearColor::Black, LastControl = FLinearColor::Black;
	};

	void SetControlOff(FTire& Tire);

	FTire Tires[4];
};
