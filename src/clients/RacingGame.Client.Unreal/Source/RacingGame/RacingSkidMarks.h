#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "rg_host.h"
#include "RacingSkidMarks.generated.h"

class UMaterialInterface;
class UProceduralMeshComponent;

/** Quad d'un ruban de trace (contrat-traces.md). P : a-gauche, a-droite, b-gauche, b-droite. */
struct FRacingSkidQuad { FVector P[4]; float Alpha[2]; float U[2]; };

namespace RacingSkid
{
	// Quad entre deux points consécutifs d'un même ruban ; faux si rubans différents ou |b − a| < 0,1 cm.
	bool MakeQuad(const rg_skid_point& A, const rg_skid_point& B, FRacingSkidQuad& Out);
}

/** Traces de pneus : décalques maillés en anneau de 16 blocs de 2 048 quads (contrat-traces.md). Chaque bloc est créé une seule
 *  fois à pleine capacité (sommets et indices fixes, quads libres dégénérés) puis seulement mis à jour : pas de recréation de section
 *  ni de proxy de rendu en course. */
UCLASS()
class ARacingSkidMarks : public AActor
{
	GENERATED_BODY()
public:
	ARacingSkidMarks();

	static constexpr int32 BlockCount = 16;
	static constexpr int32 QuadsPerBlock = 2048;

	/** Matériau des blocs, tableaux réservés une fois et création des BlockCount sections à pleine capacité (BeginPlay ; le test l'appelle sans matériau). */
	void Prepare(UMaterialInterface* Material);

	/** Quads des points reçus de l'hôte, par ruban ; envoi au rendu par Flush ou par Tick (au plus 10 par seconde). */
	void Ingest(const TArray<rg_skid_point>& NewPoints);

	/** Envoie le bloc courant s'il a changé (UpdateMeshSection, même nombre de sommets). */
	void Flush();

	UProceduralMeshComponent* GetMesh() const { return Mesh; }
	int32 GetCreateCalls() const { return CreateCalls; }
	int32 GetUpdateCalls() const { return UpdateCalls; }

protected:
	virtual void BeginPlay() override;
	virtual void Tick(float DeltaSeconds) override;

private:
	void AddQuad(const FRacingSkidQuad& Quad, const rg_skid_point& A, const rg_skid_point& B);
	void UploadCurrent();
	void NextBlock();
	/** Remplit le bloc courant de sommets confondus au point donné (triangles d'aire nulle, bornes limitées à ce point). */
	void ResetBlock(const FVector& At, const FVector& Normal);

	// Une section par bloc.
	UPROPERTY() TObjectPtr<UProceduralMeshComponent> Mesh;

	// Géométrie du seul bloc courant, toujours à pleine capacité (QuadsPerBlock * 4 sommets) : les blocs pleins ne vivent plus que dans leur section.
	TArray<FVector> Positions;
	TArray<FVector> Normals;
	TArray<FVector2D> Uvs;
	TArray<FColor> Colors;
	// Indices fixes de tous les blocs (quad q : sommets 4q à 4q + 3).
	TArray<int32> Triangles;
	int32 QuadsInBlock = 0;
	int32 CreateCalls = 0;
	int32 UpdateCalls = 0;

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
