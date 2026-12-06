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

	/** Ajoute et enregistre dans la carte un composant d'instances ; transformées en repère monde. Renvoie le nombre d'instances. */
	UFUNCTION(BlueprintCallable, Category = "RacingGame")
	int32 AddAsset(FName ComponentName, UStaticMesh* Mesh, const TArray<FTransform>& Transforms);

	virtual void Tick(float DeltaSeconds) override;
	static bool EffectOn();

private:
	bool bShown = true;
};
