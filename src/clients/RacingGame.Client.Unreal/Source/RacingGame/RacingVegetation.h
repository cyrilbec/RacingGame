#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "rg_host.h"
#include "RacingVegetation.generated.h"

class UStaticMesh;
class UTexture2D;
class UHierarchicalInstancedStaticMeshComponent;
class UMaterialInstanceDynamic;

/** Une essence de la spéciale (plan 91) : composant feuillu, composant nu optionnel (variante _bare, masqué), palette d'automne et rang dans la liste des essences de l'hôte (speciesFoliage). */
USTRUCT()
struct FRacingTreeSpecies
{
	GENERATED_BODY()

	UPROPERTY() FName Species;
	UPROPERTY() int32 Rank = -1;
	UPROPERTY() TObjectPtr<UHierarchicalInstancedStaticMeshComponent> Leafy;
	UPROPERTY() TObjectPtr<UHierarchicalInstancedStaticMeshComponent> Bare;
	UPROPERTY() TObjectPtr<UTexture2D> Palette;
	/** Couleur médiane de la palette (linéaire) : teinte du terrain lointain (plan 92). */
	UPROPERTY() FLinearColor PaletteMid = FLinearColor(0.5f, 0.4f, 0.25f);
	/** Instances dynamiques des matériaux de feuillage (M_RgFoliage), créées au premier besoin. */
	UPROPERTY(Transient) TArray<TObjectPtr<UMaterialInstanceDynamic>> Materials;
};

/** Arbres d'une spéciale : un composant d'instances hiérarchiques par essence et variante, rempli à l'import
 *  (tools/unreal/rg_vegetation_import.py). Contrat : contrat-sols.md, « Arbres ». Saisons (plan 91, contrat-contenu-saisons.md) :
 *  Tick lit view.season et pose feuillage, palette et pousse par essence sur les matériaux, choisit la variante nue sous 0,1 de feuillage. */
UCLASS()
class ARacingVegetation : public AActor
{
	GENERATED_BODY()

public:
	ARacingVegetation();

	/** Ajoute et enregistre dans la carte un composant d'instances ; transformées en repère monde. Renvoie le nombre d'instances.
	 *  Species et Rank (rang dans la liste des essences de l'hôte, négatif : essence sans saison), BareMesh (variante nue, peut être nul) et Palette (peut être nulle) : saisons ; PaletteMid : couleur médiane de la palette, pour la teinte du terrain lointain. */
	UFUNCTION(BlueprintCallable, Category = "RacingGame")
	int32 AddSpecies(FName ComponentName, UStaticMesh* Mesh, const TArray<FTransform>& Transforms, FName Species, int32 Rank, UStaticMesh* BareMesh, UTexture2D* Palette, FLinearColor PaletteMid);

	/** Pose les facteurs de saison de la vue (mode 0 : rendu d'origine). Public pour les scénarios. */
	void ApplySeason(const rg_season_view& Season);

protected:
	virtual void Tick(float DeltaSeconds) override;

private:
	/** Distance du vent et cache des ombres selon les réglages ; ne fait rien tant qu'ils ne changent pas. */
	void ApplyWind();
	/** Terrain lointain (plan 92, contrat-contenu-autres.md) : écrit SeasonFar (teinte, poids) dans MPC_RgWeather ; mêmes formules que SeasonLook.UpdateFar côté Godot. */
	void ApplyFar(const rg_season_view& Season, bool bOn);

	UPROPERTY() TArray<FRacingTreeSpecies> Entries;
	/** Dernière vue appliquée ; mode 0 neutre au départ, aucun matériau touché tant que la saison ne sort pas du mode 0. */
	rg_season_view Applied = {};
	UPROPERTY(Transient) TObjectPtr<class UMaterialParameterCollection> WeatherCollection;
	bool bApplied = false;
	int32 AppliedWindCm = -1;
	int32 AppliedShadows = -1;
};
