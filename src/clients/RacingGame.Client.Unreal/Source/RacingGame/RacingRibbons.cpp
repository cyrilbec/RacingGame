#include "RacingGameStrict.h"
#include "RacingRibbons.h"
#include "rg_host.h"
#include "RacingRender.h"
#include "HAL/IConsoleManager.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "ProceduralMeshComponent.h"

namespace
{
	TAutoConsoleVariable<int32> CVarRibbons(TEXT("rg.Ribbons"), 1,
		TEXT("Rubans de chaussee (joints, reparations, taches, plaques, passages pietons) : 1 actif (defaut), 0 coupe."), ECVF_Default);

	constexpr float CellCm = RG_RIBBON_CELL_METERS * 100.f;   // cellule publiée par l'hôte (rg_host.h), en centimètres
}

ARacingRibbons::ARacingRibbons()
{
	PrimaryActorTick.bCanEverTick = true;
	SetRootComponent(CreateDefaultSubobject<USceneComponent>(TEXT("Racine")));
}

bool ARacingRibbons::EffectOn()
{
	return CVarRibbons.GetValueOnGameThread() != 0;
}

int32 ARacingRibbons::AddRibbon(int32 Kind, const TArray<FVector>& PointsCm, float WidthMeters, float MeshWidthMeters, float LiftMeters, float Opacity, float Seed)
{
	if (Kind < 0 || Kind > 5 || PointsCm.Num() < 2) return Ribbons.Num();
	FRacingRibbon& Ribbon = Ribbons.AddDefaulted_GetRef();
	Ribbon.Kind = Kind;
	Ribbon.Points = PointsCm;
	Ribbon.WidthCm = WidthMeters * 100.f;
	Ribbon.MeshWidthCm = MeshWidthMeters * 100.f;
	Ribbon.LiftCm = LiftMeters * 100.f;
	Ribbon.Opacity = Opacity;
	Ribbon.Seed = Seed;
	return Ribbons.Num();
}

void ARacingRibbons::AppendRibbon(const FRacingRibbon& Ribbon, FBuffers& Out)
{
	const int32 Count = Ribbon.Points.Num();
	if (Count < 2) return;
	// Même construction que RoadRibbons.AddRibbon (Godot) : bande de largeur MeshWidthCm de part et d'autre de la ligne, au-dessus du sol.
	TArray<float> Along;
	Along.SetNumZeroed(Count);
	for (int32 i = 1; i < Count; ++i) Along[i] = Along[i - 1] + static_cast<float>(FVector::Dist(Ribbon.Points[i], Ribbon.Points[i - 1]));
	const float Total = FMath::Max(Along.Last(), 0.1f);
	const float Half = Ribbon.MeshWidthCm * 0.5f;
	const int32 First = Out.Vertices.Num();
	for (int32 i = 0; i < Count; ++i)
	{
		const FVector Tangent = Ribbon.Points[FMath::Min(i + 1, Count - 1)] - Ribbon.Points[FMath::Max(i - 1, 0)];
		FVector Across(Tangent.Y, -Tangent.X, 0.0);
		Across = Across.SizeSquared() < 1e-6 ? FVector(0.0, 1.0, 0.0) : Across.GetSafeNormal();
		for (int32 Side = 0; Side < 2; ++Side)
		{
			Out.Vertices.Add(Ribbon.Points[i] + Across * (Side == 0 ? -Half : Half) + FVector(0.0, 0.0, Ribbon.LiftCm));
			Out.Normals.Add(FVector::UpVector);
			Out.Tangents.Add(FProcMeshTangent(Across, false));
			Out.Uv0.Add(FVector2D(Side, Along[i] / Total));
			Out.Uv1.Add(FVector2D(Total * 0.01, Ribbon.MeshWidthCm * 0.01));   // mètres
			Out.Uv2.Add(FVector2D(Ribbon.Seed, Ribbon.WidthCm * 0.01));
			Out.Colors.Add(FColor(static_cast<uint8>(FMath::Clamp(Ribbon.Opacity, 0.f, 1.f) * 255.f + 0.5f), 0, 0, 255));
		}
	}
	for (int32 i = 0; i < Count - 1; ++i)
	{
		const int32 A = First + i * 2;
		Out.Indices.Append({ A, A + 2, A + 1, A + 1, A + 2, A + 3 });
	}
}

void ARacingRibbons::BeginPlay()
{
	Super::BeginPlay();
	UMaterialInterface* Base = LoadObject<UMaterialInterface>(nullptr, TEXT("/Game/Generated/Materials/M_RgRibbon.M_RgRibbon"));
	if (!Base)
	{
		UE_LOG(LogRacingRender, Warning, TEXT("RG_RIBBONS materiau absent : M_RgRibbon (tools/unreal/build-materials.ps1), %d rubans non poses"), Ribbons.Num());
		return;
	}
	TMap<TTuple<int32, int32, int32>, FBuffers> Cells;
	for (const FRacingRibbon& Ribbon : Ribbons)
	{
		const FVector& Start = Ribbon.Points[0];
		AppendRibbon(Ribbon, Cells.FindOrAdd(MakeTuple(Ribbon.Kind, FMath::FloorToInt(Start.X / CellCm), FMath::FloorToInt(Start.Y / CellCm))));
	}
	TMap<int32, UMaterialInstanceDynamic*> Materials;
	for (TPair<TTuple<int32, int32, int32>, FBuffers>& Cell : Cells)
	{
		const int32 Kind = Cell.Key.Get<0>();
		FBuffers& B = Cell.Value;
		UMaterialInstanceDynamic*& Material = Materials.FindOrAdd(Kind);
		if (!Material)
		{
			Material = UMaterialInstanceDynamic::Create(Base, this);
			Material->SetScalarParameterValue(TEXT("RibbonKind"), static_cast<float>(Kind));
		}
		UProceduralMeshComponent* Mesh = NewObject<UProceduralMeshComponent>(this);
		Mesh->SetupAttachment(GetRootComponent());
		Mesh->SetUsingAbsoluteLocation(true);
		Mesh->SetUsingAbsoluteRotation(true);
		Mesh->SetUsingAbsoluteScale(true);
		Mesh->SetCollisionEnabled(ECollisionEnabled::NoCollision);
		Mesh->SetCastShadow(false);
		Mesh->bAffectDistanceFieldLighting = false;
		Mesh->CreateMeshSection(0, B.Vertices, B.Indices, B.Normals, B.Uv0, B.Uv1, B.Uv2, TArray<FVector2D>(), B.Colors, B.Tangents, false);
		Mesh->SetMaterial(0, Material);
		Mesh->RegisterComponent();
		Meshes.Add(Mesh);
	}
	UE_LOG(LogRacingRender, Log, TEXT("RG_RIBBONS rubans=%d noeuds=%d"), Ribbons.Num(), Meshes.Num());
}

void ARacingRibbons::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	const bool bOn = EffectOn();
	if (bOn == bShown) return;
	bShown = bOn;
	SetActorHiddenInGame(!bOn);
}
