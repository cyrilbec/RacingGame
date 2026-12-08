#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "ProceduralMeshComponent.h"
#include "RacingRibbons.generated.h"

class UMaterialInstanceDynamic;
class UProceduralMeshComponent;

/** Un ruban d'habillage de la chaussée (description de la spéciale, clé ribbons), converti en repère Unreal (cm) à l'import. */
USTRUCT()
struct FRacingRibbon
{
	GENERATED_BODY()

	UPROPERTY() int32 Kind = 0;               // 0 joint, 1 réparation, 2 tache, 3 trace, 4 plaque ou grille, 5 passage piéton
	UPROPERTY() TArray<FVector> Points;       // cm
	UPROPERTY() float WidthCm = 0.f;          // largeur utile
	UPROPERTY() float MeshWidthCm = 0.f;      // largeur du maillage (joints élargis, publiée par la description)
	UPROPERTY() float LiftCm = 0.f;           // hauteur au-dessus du sol (publiée par la description)
	UPROPERTY() float Opacity = 1.f;
	UPROPERTY() float Seed = 0.f;
	UPROPERTY() int32 RowCount = 1;           // lignes de points (types 6 et 7 : Points est alors rangé ligne par ligne, RowCount >= 2)
	UPROPERTY() float Tone = 0.f;             // teinte (types 6 et 7)
};

/**
 * Rubans de chaussée : joints de dalles, réparations d'enrobé, taches d'huile, traces, plaques et grilles, passages piétons (RoadRibbons.cs,
 * Godot). Un maillage par type et par cellule de 100 m, matériau de décalque M_RgRibbon. Géométrie : bande de part et d'autre de la ligne
 * des points, UV0 = (travers, long), UV1 = (longueur totale, largeur du maillage) en m, UV2 = (graine, largeur utile) en m, rouge des
 * sommets = opacité. Interrupteur : variable de console rg.Ribbons (1 par défaut).
 */
UCLASS()
class ARacingRibbons : public AActor
{
	GENERATED_BODY()

public:
	ARacingRibbons();

	/** Appelé à l'import (repère Unreal, cm). Renvoie le nombre de rubans. */
	UFUNCTION(BlueprintCallable, Category = "RacingGame")
	int32 AddRibbon(int32 Kind, const TArray<FVector>& PointsCm, float WidthMeters, float MeshWidthMeters, float LiftMeters, float Opacity, float Seed);

	/** Bande à plusieurs lignes (types 6 wallfoot et 7 wallbase) : FlatPointsCm = RowCount lignes de même longueur >= 2, rangées ligne par ligne (cm). */
	UFUNCTION(BlueprintCallable, Category = "RacingGame")
	int32 AddRibbonRows(int32 Kind, const TArray<FVector>& FlatPointsCm, int32 RowCount, float WidthMeters, float Opacity, float Tone, float Seed);

	/** Sommets d'un ruban : positions (cm), tangentes de travers, UV0, UV1, UV2, couleurs, indices (essais). */
	struct FBuffers
	{
		TArray<FVector> Vertices, Normals;
		TArray<FProcMeshTangent> Tangents;
		TArray<FVector2D> Uv0, Uv1, Uv2;
		TArray<FColor> Colors;
		TArray<int32> Indices;
	};
	static void AppendRibbon(const FRacingRibbon& Ribbon, FBuffers& Out);

	virtual void BeginPlay() override;
	virtual void Tick(float DeltaSeconds) override;
	static bool EffectOn();

private:
	UPROPERTY() TArray<FRacingRibbon> Ribbons;
	UPROPERTY() TArray<TObjectPtr<UProceduralMeshComponent>> Meshes;
	bool bShown = true;
};
