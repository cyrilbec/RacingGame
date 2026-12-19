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
	Prepare(Material);
}

void ARacingSkidMarks::Prepare(UMaterialInterface* Material)
{
	constexpr int32 Vertices = QuadsPerBlock * 4;
	Positions.SetNumUninitialized(Vertices);
	Normals.SetNumUninitialized(Vertices);
	Uvs.SetNumUninitialized(Vertices);
	Colors.SetNumUninitialized(Vertices);
	Triangles.Reset(QuadsPerBlock * 6);
	for (int32 Quad = 0; Quad < QuadsPerBlock; ++Quad)
	{
		const int32 Start = Quad * 4;
		Triangles.Append({ Start, Start + 2, Start + 1, Start + 1, Start + 2, Start + 3 });
	}
	// Toutes les sections existent dès le chargement, à pleine capacité et sans surface : la course ne fait plus que les mettre à jour.
	ResetBlock(FVector::ZeroVector, FVector::UpVector);
	for (int32 Block = 0; Block < BlockCount; ++Block)
	{
		Mesh->SetMaterial(Block, Material);
		Mesh->CreateMeshSection(Block, Positions, Triangles, Normals, Uvs, Colors, {}, false);
		++CreateCalls;
	}
	Current = 0;
	QuadsInBlock = 0;
	bDirty = false;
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
	Ingest(Points);
	if (bDirty && SinceUpload >= 0.1f) UploadCurrent();
	if (SinceLog >= 5.f && QuadTotal != LoggedQuadTotal)
	{
		UE_LOG(LogRacingRender, Log, TEXT("RG_ROAD traces points=%lld rubans=%d quads=%lld"), PointTotal, LastPoints.Num(), QuadTotal);
		LoggedQuadTotal = QuadTotal;
		SinceLog = 0.f;
	}
}

void ARacingSkidMarks::Ingest(const TArray<rg_skid_point>& NewPoints)
{
	PointTotal += NewPoints.Num();
	for (const rg_skid_point& Point : NewPoints)
	{
		if (const rg_skid_point* Last = LastPoints.Find(Point.ribbon_id))
		{
			FRacingSkidQuad Quad;
			if (RacingSkid::MakeQuad(*Last, Point, Quad)) AddQuad(Quad, *Last, Point);
		}
		LastPoints.Add(Point.ribbon_id, Point);
	}
}

void ARacingSkidMarks::Flush()
{
	if (bDirty) UploadCurrent();
}

void ARacingSkidMarks::AddQuad(const FRacingSkidQuad& Quad, const rg_skid_point& A, const rg_skid_point& B)
{
	if (QuadsInBlock == QuadsPerBlock) NextBlock();
	// Premier quad d'un bloc : les sommets libres se confondent sur ce point (aire nulle, bornes du bloc = ses quads).
	if (QuadsInBlock == 0) ResetBlock(Quad.P[0], ToVector(A.normal));
	const int32 Start = QuadsInBlock * 4;
	for (int32 I = 0; I < 4; ++I)
	{
		const int32 End = I / 2;
		Positions[Start + I] = Quad.P[I];
		Normals[Start + I] = ToVector(End == 0 ? A.normal : B.normal);
		Uvs[Start + I] = FVector2D(Quad.U[I % 2], 0.f);
		Colors[Start + I] = FColor(255, 255, 255, static_cast<uint8>(FMath::RoundToInt(FMath::Clamp(Quad.Alpha[End], 0.f, 1.f) * 255.f)));
	}
	++QuadsInBlock;
	++QuadTotal;
	bDirty = true;
}

void ARacingSkidMarks::ResetBlock(const FVector& At, const FVector& Normal)
{
	for (FVector& Position : Positions) Position = At;
	for (FVector& N : Normals) N = Normal;
	for (FVector2D& Uv : Uvs) Uv = FVector2D::ZeroVector;
	for (FColor& Color : Colors) Color = FColor(255, 255, 255, 0);
}

void ARacingSkidMarks::UploadCurrent()
{
	// Même nombre de sommets que la section créée : mise à jour sur place, sans recréer le proxy de rendu.
	Mesh->UpdateMeshSection(Current, Positions, Normals, Uvs, Colors, {});
	++UpdateCalls;
	bDirty = false;
	SinceUpload = 0.f;
}

void ARacingSkidMarks::NextBlock()
{
	if (bDirty) UploadCurrent();   // les derniers quads du bloc plein
	Current = (Current + 1) % BlockCount;
	QuadsInBlock = 0;   // l'ancien contenu du bloc est écrasé au premier quad (ResetBlock) et envoyé au prochain envoi
}
