#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "RacingScatter.generated.h"

class UInstancedStaticMeshComponent;
class UMaterialInterface;
class UStaticMesh;

/**
 * Billes et débris de bord de piste : l'hôte les calcule (ScatterPublisher : pavés de 8 m autour du véhicule, positions, tailles, teintes) et les publie
 * (rg_host_copy_road_texture kind RG_ROAD_TEXTURE_SCATTER, révision rg_frame_view.scatter.revision) ; ce client ne fait qu'instancier, un
 * UInstancedStaticMeshComponent par pavé et par sorte, rechargé quand l'empreinte du pavé change. Aucun tirage, aucun index de triangles ici.
 * Interrupteur : variable de console rg.Scatter (1 par défaut) ; l'hôte coupe aussi la publication selon l'effet « Scatter » et le préréglage.
 */
UCLASS()
class RACINGGAME_API ARacingScatter : public AActor
{
	GENERATED_BODY()

public:
	ARacingScatter();

	virtual void Tick(float DeltaSeconds) override;
	static bool EffectOn();

	/** Contenu de l'hôte (en-tête, table de pavés, billes, débris) vers les composants ; renvoie le nombre d'instances posées. Statique pour les essais. */
	int32 Apply(const TArray<uint8>& Blob);

	/** Une matrice 3 x 4 par lignes (repère moteur, cm) vers la transformation d'une instance du maillage de 1 m de diamètre. */
	static FTransform GrainTransform(const float* Rows);

private:
	struct FSlot
	{
		TObjectPtr<UInstancedStaticMeshComponent> Marbles, Debris;
		uint64 Hash = 0;
		bool bUsed = false;
	};

	FSlot& NewSlot();

	UPROPERTY() TObjectPtr<UStaticMesh> Sphere;
	UPROPERTY() TObjectPtr<UMaterialInterface> MarbleMaterial;
	UPROPERTY() TObjectPtr<UMaterialInterface> DebrisMaterial;
	UPROPERTY() TArray<TObjectPtr<UInstancedStaticMeshComponent>> Components;   // tenus pour le ramasse-miettes
	TMap<int32, int32> Live;       // pavé -> indice de FSlot
	TArray<FSlot> Slots;
	TArray<int32> Free;
	uint32 Revision = 0;
	bool bShown = true;
};
