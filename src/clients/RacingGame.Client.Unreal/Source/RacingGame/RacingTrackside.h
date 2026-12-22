#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "RacingTrackside.generated.h"

class UStaticMesh;
class UHierarchicalInstancedStaticMeshComponent;

/**
 * Objets de bord de piste (pneus, glissières, poteaux, public) : un composant d'instances par objet, rempli à l'import
 * (tools/unreal/rg_trackside_import.py) depuis les positions de la description de la spéciale (clé trackside), sans règle de placement ici.
 * Portage de TracksideField (Godot) : LOD0 seul (Nanite), teinte par instance non portée. Interrupteur : variable de console rg.Trackside (1 par défaut).
 */
UCLASS()
class ARacingTrackside : public AActor
{
	GENERATED_BODY()

public:
	ARacingTrackside();

	/** Ajoute et enregistre dans la carte un composant d'instances ; transformées en repère monde. Renvoie le nombre d'instances.
	 *  SourceKeys (facultatif, même ordre que Transforms) : « fichier#rang » de la description (sourceFile, sourceIndex), cité par les liaisons replace. */
	UFUNCTION(BlueprintCallable, Category = "RacingGame")
	int32 AddAsset(FName ComponentName, UStaticMesh* Mesh, const TArray<FTransform>& Transforms, const TArray<FString>& SourceKeys);

	/** Instance posée de la clé « fichier#rang » : la masque (échelle nulle) et rend son maillage et sa transformée monde. Faux si absente ou déjà détachée. */
	bool DetachSource(const FString& Key, UStaticMesh*& OutMesh, FTransform& OutWorld);

	virtual void BeginPlay() override;
	virtual void Tick(float DeltaSeconds) override;
	static bool EffectOn();

private:
	bool bShown = true;
	/** Tables parallèles écrites à l'import : clé source, composant et rang d'instance. */
	UPROPERTY() TArray<FString> SourceKeys;
	UPROPERTY() TArray<TObjectPtr<UHierarchicalInstancedStaticMeshComponent>> SourceComponents;
	UPROPERTY() TArray<int32> SourceInstances;
};

namespace RacingRender
{
	/** Distance d'affichage (cm) des petits objets du pied de mur : réglage TracksideDistance (m) × 100 ; Auto ou absent : 6000 (60 m). */
	int32 TracksideSmallCullCm();
	/** Limite d'affichage (cm) des autres objets de bord de piste : réglage TracksideFarLimit (m, décidé par l'hôte) × 100 ; 0 : sans limite. */
	int32 TracksideFarCullCm();
	/** Réapplique cette distance aux composants Trackside_wf_* déjà posés (l'import les crée sans connaître le réglage), et les réglages
	 *  TracksideShadows (0 : sans ombre ; 1 et 2 : ombre) et TracksideFarLimit aux autres. Sans monde : ne fait rien. */
	void ApplyTracksideDistance(UWorld* World);
}
