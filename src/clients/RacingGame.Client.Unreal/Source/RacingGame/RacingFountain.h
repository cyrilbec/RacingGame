#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "RacingFountain.generated.h"

class UInstancedStaticMeshComponent;
class UMaterialInterface;
class UStaticMesh;

/** Jets d'eau et brume d'une spéciale (émetteurs WaterJet de la description) : particules sans état bouclées, posées à l'import
 *  (tools/unreal/rg_look_effects.py) et animées par le matériau M_RgFountain. Aucune logique en jeu. */
UCLASS()
class ARacingFountain : public AActor
{
	GENERATED_BODY()

public:
	ARacingFountain();

	/** Quad des particules, matériau et distance de dessin (cm). À appeler avant AddParticle. */
	UFUNCTION(BlueprintCallable, Category = "RacingGame")
	void Setup(UStaticMesh* Quad, UMaterialInterface* Material, float VisibleCm);

	/** Particule : origine (cm, monde), vitesse (cm/s), phase 0 à 1, durée (s), taille (cm), opacité, pesanteur verticale (cm/s²). */
	UFUNCTION(BlueprintCallable, Category = "RacingGame")
	void AddParticle(FVector Origin, FVector Velocity, float Phase, float Life, float Size, float Alpha, float Gravity);

private:
	UPROPERTY(VisibleAnywhere, Category = "RacingGame")
	TObjectPtr<UInstancedStaticMeshComponent> Particles;
};
