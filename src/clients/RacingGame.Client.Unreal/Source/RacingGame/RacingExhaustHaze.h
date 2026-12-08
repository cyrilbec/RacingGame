#pragma once

#include "CoreMinimal.h"
#include "Components/StaticMeshComponent.h"
#include "RacingExhaustHaze.generated.h"

/**
 * Air chaud des échappements (plan 85, contrat-unreal.md) : plan de 0,35 m x 0,6 m, 0,1 m derrière le point Exhaust du modèle, toujours
 * tourné vers la caméra autour de l'axe vertical, dont le matériau M_RgExhaustHaze (réfraction, paramètre Strength) déforme le fond.
 * Équivalent de ExhaustHaze (Godot) : même intensité k, mêmes dimensions.
 */
UCLASS()
class RACINGGAME_API URacingExhaustHaze : public UStaticMeshComponent
{
	GENERATED_BODY()

public:
	URacingExhaustHaze();

	/** Intensité k = clamp(0,25 + 0,75 x accélérateur, 0, 1) ; 0 si le régime ou la vitesse (m/s) est nul. */
	static float Compute(float Throttle01, float Rpm, float SpeedMps);
	/** Réglage effectif ExhaustHaze : 0 coupé, 1 actif (Auto : 0, 0, 1, 1 selon le préréglage). */
	static int32 EffectiveSetting();

	/** Crée le composant sous Parent à LocalCm (repère de Parent) si Setting l'active ; nul sinon, ou si le plan ou le matériau manque. */
	static URacingExhaustHaze* Create(AActor* Owner, USceneComponent* Parent, const FVector& LocalCm, int32 Setting);

	/** Intensité et orientation : CameraLocation (monde, cm) pour la rotation autour de l'axe vertical. */
	void Present(float Throttle01, float Rpm, float SpeedMps, const FVector& CameraLocation);

	float GetStrength() const { return Strength; }

private:
	UPROPERTY() TObjectPtr<UMaterialInstanceDynamic> Material;
	float Strength = 0.f;
};
