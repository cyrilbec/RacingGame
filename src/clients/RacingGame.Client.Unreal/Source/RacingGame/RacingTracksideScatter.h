#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "RacingTracksideScatter.generated.h"

class UStaticMesh;
class UWorld;

/**
 * Cailloux et débris en bord de piste (plan 86) : un composant d'instances par palier et par modèle, rempli à l'import
 * (tools/unreal/rg_scatter_import.py) ; aucune règle de placement ici. Chaque composant porte l'étiquette RgScatterTier<N> (N de 1 à 3).
 */
UCLASS()
class ARacingTracksideScatter : public AActor
{
	GENERATED_BODY()

public:
	ARacingTracksideScatter();

	/** Ajoute et enregistre un composant d'instances du palier Tier (1 à 3) : Nanite, ombres portées, aucune collision. Transformées en repère monde. Renvoie le nombre d'instances. */
	UFUNCTION(BlueprintCallable, Category = "RacingGame")
	int32 AddTier(FName ComponentName, UStaticMesh* Mesh, const TArray<FTransform>& Transforms, int32 Tier);

	virtual void BeginPlay() override;
};

namespace RacingRender
{
	/** Étiquette de composant du palier Tier (1 à 3) : RgScatterTier<N>. */
	FName ScatterTierTag(int32 Tier);
	/** Paliers affichés pour Value (0, 50, 100, 150 : 0 à 3) ; négatif = Auto : préréglage (0 à 3 de Bas à Ultra). */
	int32 ScatterVisibleTiers(int32 Value);
	/** Réglage UnrealTracksideScatter (plan 86). Setting : RG_HOST_RENDER_SETTING_UNREAL_TRACKSIDE_SCATTER ; affiche les composants des paliers 1 à ScatterVisibleTiers(Value), cache les autres. Sans monde : ne fait rien. */
	void ApplyScatter(int32 Setting, int32 Value, UWorld* World);
}
