#include "RacingGameStrict.h"
#include "RacingSkidMarks.h"
#include "RacingHostSubsystem.h"
#include "RacingRender.h"
#include "ProceduralMeshComponent.h"
#include "Engine/GameInstance.h"
#include "Materials/MaterialInterface.h"
#include "ShaderCompiler.h"

namespace
{
	FVector ToVector(const rg_vec3& V) { return FVector(V.x, V.y, V.z); }
}

bool RacingSkid::MakeQuad(const rg_skid_point& A, const rg_skid_point& B, FRacingSkidQuad& Out)
{
	if (A.ribbon_id != B.ribbon_id) return false;
	const FVector PositionA = ToVector(A.position);
	const FVector PositionB = ToVector(B.position);
	const FVector Delta = PositionB - PositionA;
	if (Delta.Size() < 0.1) return false;
	const FVector NormalA = ToVector(A.normal);
	const FVector Lateral = FVector::CrossProduct(NormalA, Delta).GetSafeNormal();
	const FVector LiftA = NormalA;   // 1 cm au-dessus de la route
	const FVector LiftB = ToVector(B.normal);
	Out.P[0] = PositionA - Lateral * (A.width * 0.5f) + LiftA;
	Out.P[1] = PositionA + Lateral * (A.width * 0.5f) + LiftA;
	Out.P[2] = PositionB - Lateral * (B.width * 0.5f) + LiftB;
	Out.P[3] = PositionB + Lateral * (B.width * 0.5f) + LiftB;
	Out.Alpha[0] = A.intensity01;
	Out.Alpha[1] = B.intensity01;
	Out.U[0] = 0.f;
	Out.U[1] = 1.f;
	return true;
}

ARacingSkidMarks::ARacingSkidMarks()
{
	PrimaryActorTick.bCanEverTick = true;
	Mesh = CreateDefaultSubobject<UProceduralMeshComponent>(TEXT("Skid"));
	SetRootComponent(Mesh);
	Mesh->SetCollisionEnabled(ECollisionEnabled::NoCollision);
	Mesh->SetCastShadow(false);
	Mesh->bAffectDistanceFieldLighting = false;
	Mesh->TranslucencySortPriority = 10;   // au-dessus des décalques de route (priorité 0)
}

void ARacingSkidMarks::BeginPlay()
{
	Super::BeginPlay();
	UMaterialInterface* Material = LoadObject<UMaterialInterface>(nullptr, TEXT("/Game/Generated/Materials/M_RgSkid.M_RgSkid"));
	if (!Material)
	{
		UE_LOG(LogRacingRender, Error, TEXT("RG_ROAD materiau absent : M_RgSkid (tools/unreal/build-materials.ps1)"));
		SetActorTickEnabled(false);
		return;
	}
	Material->EnsureIsComplete();
	if (GShaderCompilingManager) GShaderCompilingManager->FinishAllCompilation();
	for (int32 Block = 0; Block < BlockCount; ++Block) Mesh->SetMaterial(Block, Material);
}

void ARacingSkidMarks::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	UGameInstance* Instance = GetGameInstance();
	URacingHostSubsystem* Host = Instance ? Instance->GetSubsystem<URacingHostSubsystem>() : nullptr;
	if (!Host) return;
	SinceUpload += DeltaSeconds;
	SinceLog += DeltaSeconds;
	Host->TakeSkidPoints(Points);
	PointTotal += Points.Num();
	for (const rg_skid_point& Point : Points)
	{
		if (const rg_skid_point* Last = LastPoints.Find(Point.ribbon_id))
		{
			FRacingSkidQuad Quad;
			if (RacingSkid::MakeQuad(*Last, Point, Quad)) AddQuad(Quad, *Last, Point);
		}
		LastPoints.Add(Point.ribbon_id, Point);
	}
	if (bDirty && SinceUpload >= 0.1f) UploadCurrent();
	if (SinceLog >= 5.f && QuadTotal != LoggedQuadTotal)
	{
		UE_LOG(LogRacingRender, Log, TEXT("RG_ROAD traces points=%lld rubans=%d quads=%lld"), PointTotal, LastPoints.Num(), QuadTotal);
		LoggedQuadTotal = QuadTotal;
		SinceLog = 0.f;
	}
}

void ARacingSkidMarks::AddQuad(const FRacingSkidQuad& Quad, const rg_skid_point& A, const rg_skid_point& B)
{
	if (Triangles.Num() == QuadsPerBlock * 6) NextBlock();
	const int32 Start = Positions.Num();
	for (int32 I = 0; I < 4; ++I)
	{
		const int32 End = I / 2;
		Positions.Add(Quad.P[I]);
		Normals.Add(ToVector(End == 0 ? A.normal : B.normal));
		Uvs.Add(FVector2D(Quad.U[I % 2], 0.f));
		Colors.Add(FColor(255, 255, 255, static_cast<uint8>(FMath::RoundToInt(FMath::Clamp(Quad.Alpha[End], 0.f, 1.f) * 255.f))));
	}
	Triangles.Append({ Start, Start + 2, Start + 1, Start + 1, Start + 2, Start + 3 });
	++QuadTotal;
	bDirty = true;
}

void ARacingSkidMarks::UploadCurrent()
{
	Mesh->CreateMeshSection(Current, Positions, Triangles, Normals, Uvs, Colors, {}, false);
	bDirty = false;
	SinceUpload = 0.f;
}

void ARacingSkidMarks::NextBlock()
{
	if (bDirty) UploadCurrent();   // les derniers quads du bloc plein
	Current = (Current + 1) % BlockCount;
	Mesh->ClearMeshSection(Current);
	Positions.Reset();
	Normals.Reset();
	Uvs.Reset();
	Colors.Reset();
	Triangles.Reset();
}
