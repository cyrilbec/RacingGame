#pragma once

#include "CoreMinimal.h"
#include "RacingVehicleScene.h"

class UMaterialInstanceDynamic;
class USceneComponent;
class USpotLightComponent;

/**
 * Feux de nuit d'une voiture (plan 89, contrat-feux-voitures.md), portage de VehicleLamps.cs (Godot) : projecteurs en candela aux ancres du
 * bloc lamps, lentilles émissives (phares, feux arrière, stop, feu de pluie) par le paramètre EmissiveFactor / EmissiveStrength de M_RgCarLens.
 * Joueur et adversaires : mêmes calculs. Mode 0 du ciel : Present(false, ...) éteint tout et rend les lentilles à leur valeur de l'import.
 * Les composants appartiennent à l'acteur (RegisterComponent) ; les instances dynamiques à leurs maillages.
 */
class RACINGGAME_API FRacingCarLamps
{
public:
	/** Plafond de sources réelles par voiture : deux projecteurs (contrat-eclairage-circuits.md, plafonds revus au prompt 12). */
	static constexpr int32 MaxSpots = 2;
	/** Luminance des lentilles de phare allumées (nits), comme HeadlightLensNits (Godot) ; valeur de départ à régler. */
	static constexpr float HeadlightLensNits = 20000.f;
	/** Portée du projecteur (cm). */
	static constexpr float SpotRangeCm = 12000.f;

	/**
	 * Model : composant du modèle importé ; Factor et Origin : repère de VehicleModelNormalizer (mètres Godot par mètre importé, origine en cm) ;
	 * Owner : acteur propriétaire. Faux sans bloc lamps ni ancre ni lentille.
	 */
	bool Create(AActor* Owner, USceneComponent* Model, const RacingVehicleScene::FLamps& Lamps, double Factor, const FVector& Origin);

	/**
	 * Une image. Flags : bits de rg_lamps_view (1 phares, 2 feux arrière, 4 stop, 8 pluie, 16 lumière réelle) ; EmissiveScale : view.sky.emissive_scale ;
	 * bShadow : le premier projecteur projette une ombre (joueur, réglage actif). bActive faux : mode 0 du ciel.
	 */
	void Present(bool bActive, uint8 Flags, float EmissiveScale, bool bShadow);

	float DashboardNightDim() const { return Lamps.DashboardNightDim; }
	int32 NumSpots() const { return Spots.Num(); }
	int32 NumLenses() const { return Lenses.Num(); }

private:
	struct FLens
	{
		UMaterialInstanceDynamic* Material = nullptr;
		int32 Roles = 0;   // 1 phare, 2 feu arrière, 4 pluie
		FLinearColor RestFactor = FLinearColor::Black;
		float RestStrength = 1.f;
		float LastNits = -1.f;
		FLinearColor LastColor = FLinearColor::Black;
		bool bRest = true;
	};

	void CollectLenses(USceneComponent* Model);

	RacingVehicleScene::FLamps Lamps;
	TArray<TObjectPtr<USpotLightComponent>> Spots;
	TArray<FLens> Lenses;
	FLinearColor HeadColor = FLinearColor::White;
	bool bRealOn = false;
	bool bShadowApplied = false;
};
