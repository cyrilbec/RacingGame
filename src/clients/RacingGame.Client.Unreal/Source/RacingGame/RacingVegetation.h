#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "RacingVegetation.generated.h"

class UStaticMesh;

/** Arbres d'une spéciale : un composant d'instances hiérarchiques par essence et variante, rempli à l'import
 *  (tools/unreal/rg_vegetation_import.py). Contrat : contrat-sols.md, « Arbres ». */
UCLASS()
class ARacingVegetation : public AActor
{
	GENERATED_BODY()

public:
	ARacingVegetation();

	/** Ajoute et enregistre dans la carte un composant d'instances ; transformées en repère monde. Renvoie le nombre d'instances. */
	UFUNCTION(BlueprintCallable, Category = "RacingGame")
	int32 AddSpecies(FName ComponentName, UStaticMesh* Mesh, const TArray<FTransform>& Transforms);
};
