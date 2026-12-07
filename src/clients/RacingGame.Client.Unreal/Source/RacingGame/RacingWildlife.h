#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "RacingHostApi.h"
#include "RacingWildlife.generated.h"

class UStaticMesh;
class UInstancedStaticMeshComponent;

/**
 * Oiseaux de la spéciale (plan 64, contrat-rendu.md) : un composant d'instances par (espèce, maillage posé ou en vol, niveau de détail), rempli
 * à l'import (tools/unreal/rg_wildlife.py) d'après l'objet birds de la description de scène. Positions, orientations, battement et tête viennent
 * de rg_host_birds (repère du moteur) ; le matériau déforme les sommets avec les données par instance (phase, amplitude, tête). Aucune règle de
 * comportement ni de distance ici. Liste d'espèces vide à l'import : aucun acteur, donc aucun composant. Interrupteur : variable de console
 * rg.Birds (1 par défaut).
 */
UCLASS()
class RACINGGAME_API ARacingWildlife : public AActor
{
	GENERATED_BODY()

public:
	ARacingWildlife();

	/** Crée les quatre composants de l'espèce d'indice Species (indice de birds.species) ; un maillage nul n'en crée pas. Rend le nombre créé. */
	UFUNCTION(BlueprintCallable, Category = "RacingGame")
	int32 AddSpecies(int32 Species, UStaticMesh* GroundLod0, UStaticMesh* GroundLod1, UStaticMesh* FlyLod0, UStaticMesh* FlyLod1);

	virtual void Tick(float DeltaSeconds) override;

	static bool EffectOn();
	/** Correction du repère local du maillage importé (envergure selon X, bec vers -Y) vers le repère du moteur (envergure selon Y, bec vers +X). */
	static FQuat MeshCorrection();
	/** Indice du groupe (espèce, maillage 0 posé ou 1 vol, niveau de détail 0 ou 1). */
	static int32 GroupIndex(int32 Species, int32 Mesh, int32 Lod) { return (Species * 2 + Mesh) * 2 + Lod; }
	/** Transformation d'une instance : position et orientation du moteur, échelle uniforme, correction du maillage. */
	static FTransform InstanceTransform(const rg_bird& Bird);
	/** Nombre de composants créés (0 sans espèce). */
	int32 GroupCount() const;
	/** Nombre d'instances visibles du groupe (0 hors indice). */
	int32 VisibleInstances(int32 Species, int32 Mesh, int32 Lod) const;
	/** Applique une image d'oiseaux sans passer par l'hôte (tests) : même chemin que Tick. */
	void ApplyBirds(TConstArrayView<rg_bird> Birds);

private:
	void ApplyGroup(UInstancedStaticMeshComponent* Component, const TArray<FTransform>& Transforms, const TArray<float>& Data);

	UPROPERTY()
	TArray<TObjectPtr<UInstancedStaticMeshComponent>> Groups;

	TArray<rg_bird> Frame;
	TArray<TArray<FTransform>> Transforms;
	TArray<TArray<float>> CustomData;
	bool bShown = true;
};
