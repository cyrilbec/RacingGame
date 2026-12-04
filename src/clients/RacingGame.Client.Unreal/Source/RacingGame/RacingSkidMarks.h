#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "rg_host.h"
#include "RacingSkidMarks.generated.h"

class UProceduralMeshComponent;

/** Quad d'un ruban de trace (contrat-traces.md). P : a-gauche, a-droite, b-gauche, b-droite. */
struct FRacingSkidQuad { FVector P[4]; float Alpha[2]; float U[2]; };

namespace RacingSkid
{
	// Quad entre deux points consécutifs d'un même ruban ; faux si rubans différents ou |b − a| < 0,1 cm.
	bool MakeQuad(const rg_skid_point& A, const rg_skid_point& B, FRacingSkidQuad& Out);
}

/** Traces de pneus : décalques maillés en anneau de 16 blocs de 2 048 quads (contrat-traces.md). */
UCLASS()
class ARacingSkidMarks : public AActor
{
	GENERATED_BODY()
public:
	ARacingSkidMarks();

protected:
	virtual void BeginPlay() override;
	virtual void Tick(float DeltaSeconds) override;

private:
	static constexpr int32 BlockCount = 16;
	static constexpr int32 QuadsPerBlock = 2048;

	void AddQuad(const FRacingSkidQuad& Quad, const rg_skid_point& A, const rg_skid_point& B);
	void UploadCurrent();
	void NextBlock();

	// Une section par bloc.
	UPROPERTY() TObjectPtr<UProceduralMeshComponent> Mesh;

	// Géométrie du seul bloc courant : les blocs pleins ne vivent plus que dans leur section.
	TArray<FVector> Positions;
	TArray<FVector> Normals;
	TArray<FVector2D> Uvs;
	TArray<FColor> Colors;
	TArray<int32> Triangles;

	TArray<rg_skid_point> Points;
	TMap<uint32, rg_skid_point> LastPoints;   // dernier point connu de chaque ruban
	int32 Current = 0;
	bool bDirty = false;
	float SinceUpload = 0.f;
	float SinceLog = 0.f;
	int64 PointTotal = 0;
	int64 QuadTotal = 0;
	int64 LoggedQuadTotal = 0;
};
