#include "RacingGameStrict.h"
#include "RacingGrass.h"

#include "RacingRender.h"
#include "RacingRoadSurface.h"
#include "EngineUtils.h"
#include "RacingRenderQuality.h"
#include "Camera/PlayerCameraManager.h"
#include "Components/InstancedStaticMeshComponent.h"
#include "Components/SceneComponent.h"
#include "Engine/StaticMesh.h"
#include "GameFramework/PlayerController.h"
#include "Materials/MaterialInstanceDynamic.h"

namespace
{
	// Budget propre à Unreal (Godot n'a pas d'ISM). Pavé, marge, ombre, points par côté, pente et hachage du placement : décrits par l'hôte (SetPlacement).
	constexpr int32 ChunksPerFrame = 3, JumpChunks = 24;
	// Un ISM n'a pas de nombre d'instances visibles : les rangs sont répartis en tranches, masquées entières avec la distance.
	constexpr int32 Bands = 4;
	constexpr float BandStart[Bands + 1] = { 0.f, 0.28f, 0.48f, 0.72f, 1.f };
	constexpr int32 CustomFloats = 9;
}

FIntPoint ARacingGrass::CellOf(float X, float Z) const { return FIntPoint(FMath::FloorToInt32(X / ChunkMeters), FMath::FloorToInt32(Z / ChunkMeters)); }

/** Distance horizontale d'un point au pavé (m), 0 à l'intérieur. */
float ARacingGrass::DistanceTo(const FIntPoint& Cell, const FVector2f& At) const
{
	const float Dx = FMath::Max3(0.f, Cell.X * ChunkMeters - At.X, At.X - (Cell.X + 1) * ChunkMeters);
	const float Dz = FMath::Max3(0.f, Cell.Y * ChunkMeters - At.Y, At.Y - (Cell.Y + 1) * ChunkMeters);
	return FMath::Sqrt(Dx * Dx + Dz * Dz);
}

/** Tirage stable dans [0, 1[ attaché à un point de la grille : paramètres du hachage publiés par l'hôte (grass.hash de la description). */
float ARacingGrass::Hash(int32 X, int32 Z, int32 Salt) const
{
	if (HashParameters.Num() != 7) return 0.f;
	uint32 H = uint32(X) * uint32(HashParameters[0]) + uint32(Z) * uint32(HashParameters[1]) + uint32(Salt) * uint32(HashParameters[2]);
	H = (H ^ (H >> HashParameters[4])) * uint32(HashParameters[3]);
	H ^= H >> HashParameters[5];
	return float(H & uint32(HashParameters[6])) / 16777216.f;
}

ARacingGrass::ARacingGrass()
{
	PrimaryActorTick.bCanEverTick = true;
	PrimaryActorTick.TickGroup = TG_PostUpdateWork;   // la caméra de l'image est déjà posée
	USceneComponent* Root = CreateDefaultSubobject<USceneComponent>(TEXT("Racine"));
	Root->SetMobility(EComponentMobility::Static);
	SetRootComponent(Root);
}

void ARacingGrass::SetTuft(UStaticMesh* Mesh) { Tuft = Mesh; }

void ARacingGrass::SetPlacement(float InChunkMeters, float InMarginMeters, float InShadowMeters, int32 InPointsPerSide, float InMinUpNormal, const TArray<int32>& InHashParameters)
{
	Modify();
	ChunkMeters = InChunkMeters;
	ReleaseMarginMeters = InMarginMeters;
	ShadowMeters = InShadowMeters;
	FullPointsPerSide = InPointsPerSide;
	MinUpNormal = InMinUpNormal;
	HashParameters = InHashParameters;
}

void ARacingGrass::SetLayout(float InRadiusMeters, float InFullDensityMeters, float InSparseDensityMeters, float InFarDensity)
{
	Modify();
	RadiusMeters = InRadiusMeters;
	FullDensityMeters = InFullDensityMeters;
	ThinDensityMeters = InSparseDensityMeters;
	FarDensity = InFarDensity;
}

int32 ARacingGrass::AddSurface(UMaterialInterface* BladeMaterial, const TArray<FVector>& Corners, const TArray<FVector2D>& Uvs)
{
	if (!BladeMaterial || Corners.Num() != Uvs.Num()) return 0;
	Modify();
	FRacingGrassSurface& Surface = Surfaces.AddDefaulted_GetRef();
	Surface.Material = BladeMaterial;
	Surface.Corners.Reserve(Corners.Num());
	Surface.Uvs.Reserve(Uvs.Num());
	for (int32 T = 0; T + 2 < Corners.Num(); T += 3)
	{
		const FVector Normal = FVector::CrossProduct(Corners[T + 1] - Corners[T], Corners[T + 2] - Corners[T]);
		const double Length = Normal.Size();
		if (Length < 1e-2 || FMath::Abs(Normal.Z) < MinUpNormal * Length) continue;
		for (int32 I = 0; I < 3; ++I)
		{
			Surface.Corners.Emplace(Corners[T + I]);
			Surface.Uvs.Emplace(Uvs[T + I]);
		}
	}
	return Surface.Corners.Num() / 3;
}

void ARacingGrass::BeginPlay()
{
	Super::BeginPlay();
	auto ToGodot = [](const FVector3f& P) { return FVector3f(P.Y * 0.01f, P.Z * 0.01f, -P.X * 0.01f); };
	for (int32 S = 0; S < Surfaces.Num(); ++S)
	{
		const FRacingGrassSurface& Surface = Surfaces[S];
		UMaterialInstanceDynamic* Material = UMaterialInstanceDynamic::Create(Surface.Material, this);
		if (Material)
		{
			Material->SetScalarParameterValue(TEXT("Radius"), RadiusMeters);
			Material->SetScalarParameterValue(TEXT("FullDensity"), FullDensityMeters);
			Material->SetScalarParameterValue(TEXT("ThinDensity"), ThinDensityMeters);
			Material->SetScalarParameterValue(TEXT("FarDensity"), FarDensity);
		}
		Materials.Add(Material);
		for (int32 T = 0; T + 2 < Surface.Corners.Num(); T += 3)
		{
			const int32 Id = Triangles.Num();
			FTriangle& Triangle = Triangles.AddDefaulted_GetRef();
			Triangle.A = ToGodot(Surface.Corners[T]);
			Triangle.B = ToGodot(Surface.Corners[T + 1]);
			Triangle.C = ToGodot(Surface.Corners[T + 2]);
			Triangle.UvA = Surface.Uvs[T];
			Triangle.UvB = Surface.Uvs[T + 1];
			Triangle.UvC = Surface.Uvs[T + 2];
			Triangle.Surface = S;
			const FIntPoint Low = CellOf(FMath::Min3(Triangle.A.X, Triangle.B.X, Triangle.C.X), FMath::Min3(Triangle.A.Z, Triangle.B.Z, Triangle.C.Z));
			const FIntPoint High = CellOf(FMath::Max3(Triangle.A.X, Triangle.B.X, Triangle.C.X), FMath::Max3(Triangle.A.Z, Triangle.B.Z, Triangle.C.Z));
			for (int32 Z = Low.Y; Z <= High.Y; ++Z)
				for (int32 X = Low.X; X <= High.X; ++X) Cells.FindOrAdd(FIntPoint(X, Z)).Add(Id);
		}
	}
	if (!Tuft) UE_LOG(LogRacingRender, Error, TEXT("RG_GRASS maillage de touffe absent (tools/unreal/build-materials.ps1 puis import-content.ps1)"));
	UE_LOG(LogRacingRender, Log, TEXT("RG_GRASS materiaux=%d triangles=%d paves_possibles=%d uv_touffe=%d"), Surfaces.Num(), Triangles.Num(), Cells.Num(),
		Tuft ? Tuft->GetNumTexCoords(0) : 0);
}

void ARacingGrass::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	const APlayerController* Controller = GetWorld() ? GetWorld()->GetFirstPlayerController() : nullptr;
	if (!Tuft || Triangles.IsEmpty() || ChunkMeters <= 0.f || !Controller || !Controller->PlayerCameraManager) return;
	const float Density = RacingRender::GrassDensity();
	if (Density != CurrentDensity) SetDensity(Density);
	if (PointsPerSide == 0) return;
	const FVector Eye = Controller->PlayerCameraManager->GetCameraLocation();
	if (!RoadSurface.IsValid())
		for (TActorIterator<ARacingRoadSurface> It(GetWorld()); It; ++It) { RoadSurface = *It; break; }
	for (UMaterialInstanceDynamic* Material : Materials)
	{
		if (!Material) continue;
		Material->SetVectorParameterValue(TEXT("Eye"), FLinearColor(float(Eye.X), float(Eye.Y), float(Eye.Z)));
		if (RoadSurface.IsValid()) RoadSurface->GetFields().Apply(Material, false);   // herbe couchée ou arrachée (champ de l'hôte)
	}
	const FVector2f At(float(Eye.Y * 0.01), float(-Eye.X * 0.01));
	Release(At);
	Build(At);
	Refresh(At);
}

void ARacingGrass::SetDensity(float Density)
{
	CurrentDensity = Density;
	for (TPair<FIntPoint, FRacingGrassChunk>& Pair : Live) Recycle(Pair.Value);
	Live.Reset();
	PointsPerSide = Density > 0.f ? FMath::RoundToInt32(FullPointsPerSide * FMath::Sqrt(Density)) : 0;
	const int32 Count = PointsPerSide * PointsPerSide;
	// Ordre fixe et mélangé des points d'un pavé : tout préfixe couvre le pavé uniformément.
	Order.SetNumUninitialized(Count);
	for (int32 I = 0; I < Count; ++I) Order[I] = I;
	FRandomStream Random(5);
	for (int32 I = Count - 1; I > 0; --I) Order.Swap(I, Random.RandRange(0, I));
	Points.SetNumUninitialized(Count);
	PointUvs.SetNumUninitialized(Count);
	SurfaceAt.SetNumUninitialized(Count);
	UE_LOG(LogRacingRender, Log, TEXT("RG_GRASS densite=%.2f points_par_pave=%d"), Density, Count);
}

void ARacingGrass::Release(const FVector2f& At)
{
	for (auto It = Live.CreateIterator(); It; ++It)
	{
		if (DistanceTo(It.Key(), At) <= RadiusMeters + ReleaseMarginMeters) continue;
		Recycle(It.Value());
		It.RemoveCurrent();
	}
}

void ARacingGrass::Recycle(FRacingGrassChunk& Chunk)
{
	for (const FRacingGrassChunk::FPart& Part : Chunk.Parts)
	{
		Part.Component->SetVisibility(false);
		Pool.Add(Part.Component);
	}
	Chunk.Parts.Reset();
}

void ARacingGrass::Build(const FVector2f& At)
{
	TArray<TPair<float, FIntPoint>> Missing;
	const FIntPoint Centre = CellOf(At.X, At.Y);
	const int32 Reach = FMath::CeilToInt32(RadiusMeters / ChunkMeters);
	for (int32 Z = Centre.Y - Reach; Z <= Centre.Y + Reach; ++Z)
		for (int32 X = Centre.X - Reach; X <= Centre.X + Reach; ++X)
		{
			const FIntPoint Cell(X, Z);
			if (!Cells.Contains(Cell) || Live.Contains(Cell)) continue;
			const float Distance = DistanceTo(Cell, At);
			if (Distance <= RadiusMeters) Missing.Emplace(Distance, Cell);
		}
	if (Missing.IsEmpty()) return;
	Missing.Sort([](const TPair<float, FIntPoint>& A, const TPair<float, FIntPoint>& B) { return A.Key < B.Key; });
	const bool bJump = Missing.Num() > JumpChunks;
	const int32 Count = bJump ? Missing.Num() : FMath::Min(ChunksPerFrame, Missing.Num());
	const double Start = FPlatformTime::Seconds();
	for (int32 I = 0; I < Count; ++I) Fill(Missing[I].Value, Live.Add(Missing[I].Value));
	if (bJump)
	{
		int32 Components = 0, Instances = 0;
		for (const TPair<FIntPoint, FRacingGrassChunk>& Pair : Live)
			for (const FRacingGrassChunk::FPart& Part : Pair.Value.Parts)
			{
				++Components;
				Instances += Part.Component->GetInstanceCount();
			}
		UE_LOG(LogRacingRender, Log, TEXT("RG_GRASS saut paves=%d composants=%d touffes=%d ms=%.1f"), Count, Components, Instances,
			1000.0 * (FPlatformTime::Seconds() - Start));
	}
}

void ARacingGrass::Refresh(const FVector2f& At)
{
	for (TPair<FIntPoint, FRacingGrassChunk>& Pair : Live)
	{
		const float Distance = DistanceTo(Pair.Key, At);
		const float Density = 1.f - (1.f - FarDensity) * FMath::SmoothStep(FullDensityMeters, ThinDensityMeters, Distance);
		const float Limit = FMath::Min(1.f, Density * 1.08f);
		const bool bShadow = Distance < ShadowMeters;
		for (const FRacingGrassChunk::FPart& Part : Pair.Value.Parts)
		{
			const bool bVisible = BandStart[Part.Band] < Limit;
			if (Part.Component->GetVisibleFlag() != bVisible) Part.Component->SetVisibility(bVisible);
			if (bool(Part.Component->CastShadow) != bShadow) Part.Component->SetCastShadow(bShadow);
		}
	}
}

/** Pose les touffes d'un pavé : grille tirée au hasard, chaque point sur le triangle le plus haut qui le contient. */
void ARacingGrass::Fill(const FIntPoint& Cell, FRacingGrassChunk& Chunk)
{
	const int32 Side = PointsPerSide, Count = Side * Side;
	const float Spacing = ChunkMeters / Side;
	for (int32& Surface : SurfaceAt) Surface = INDEX_NONE;
	const float X0 = Cell.X * ChunkMeters, Z0 = Cell.Y * ChunkMeters;
	for (const int32 Id : Cells[Cell])
	{
		const FTriangle& T = Triangles[Id];
		const float Denominator = (T.B.Z - T.C.Z) * (T.A.X - T.C.X) + (T.C.X - T.B.X) * (T.A.Z - T.C.Z);
		if (FMath::Abs(Denominator) < 1e-6f) continue;
		const int32 I0 = FMath::Max(0, FMath::FloorToInt32((FMath::Min3(T.A.X, T.B.X, T.C.X) - X0) / Spacing));
		const int32 I1 = FMath::Min(Side - 1, FMath::FloorToInt32((FMath::Max3(T.A.X, T.B.X, T.C.X) - X0) / Spacing));
		const int32 J0 = FMath::Max(0, FMath::FloorToInt32((FMath::Min3(T.A.Z, T.B.Z, T.C.Z) - Z0) / Spacing));
		const int32 J1 = FMath::Min(Side - 1, FMath::FloorToInt32((FMath::Max3(T.A.Z, T.B.Z, T.C.Z) - Z0) / Spacing));
		for (int32 J = J0; J <= J1; ++J)
			for (int32 I = I0; I <= I1; ++I)
			{
				const int32 Gi = Cell.X * Side + I, Gj = Cell.Y * Side + J;
				const float X = X0 + (I + Hash(Gi, Gj, 0)) * Spacing, Z = Z0 + (J + Hash(Gi, Gj, 1)) * Spacing;
				const float A = ((T.B.Z - T.C.Z) * (X - T.C.X) + (T.C.X - T.B.X) * (Z - T.C.Z)) / Denominator;
				const float B = ((T.C.Z - T.A.Z) * (X - T.C.X) + (T.A.X - T.C.X) * (Z - T.C.Z)) / Denominator;
				const float C = 1.f - A - B;
				if (A < 0.f || B < 0.f || C < 0.f) continue;
				const float Y = A * T.A.Y + B * T.B.Y + C * T.C.Y;
				const int32 K = J * Side + I;
				if (SurfaceAt[K] != INDEX_NONE && Y <= Points[K].Y) continue;
				Points[K] = FVector3f(X, Y, Z);
				PointUvs[K] = T.UvA * A + T.UvB * B + T.UvC * C;
				SurfaceAt[K] = T.Surface;
			}
	}

	TArray<FTransform> Transforms;
	TArray<float> Data;
	for (int32 Surface = 0; Surface < Surfaces.Num(); ++Surface)
		for (int32 Band = 0; Band < Bands; ++Band)
		{
			Transforms.Reset();
			Data.Reset();
			// Rangs r tels que (r + 0,5) / Count tombe dans la tranche.
			const int32 First = FMath::Max(0, FMath::CeilToInt32(BandStart[Band] * Count - 0.5f));
			const int32 End = FMath::Min(Count, FMath::CeilToInt32(BandStart[Band + 1] * Count - 0.5f));
			for (int32 Rank = First; Rank < End; ++Rank)
			{
				const int32 K = Order[Rank];
				if (SurfaceAt[K] != Surface) continue;
				const int32 Gi = Cell.X * Side + K % Side, Gj = Cell.Y * Side + K / Side;
				const float Yaw = Hash(Gi, Gj, 2) * UE_TWO_PI, Scale = 0.8f + 0.45f * Hash(Gi, Gj, 3);
				const FVector3f& P = Points[K];
				const FVector Root(-100.0 * P.Z, 100.0 * P.X, 100.0 * P.Y);
				Transforms.Emplace(FRotator(0.0, FMath::RadiansToDegrees(Yaw), 0.0), Root, FVector(Scale));
				const float Values[CustomFloats] = { PointUvs[K].X, PointUvs[K].Y, (Rank + 0.5f) / Count, Hash(Gi, Gj, 4),
					float(Root.X), float(Root.Y), float(Root.Z), FMath::Cos(Yaw) * Scale, FMath::Sin(Yaw) * Scale };
				Data.Append(Values, CustomFloats);
			}
			if (Transforms.IsEmpty()) continue;
			UInstancedStaticMeshComponent* Component = Take();
			Component->SetMaterial(0, Materials[Surface]);
			Component->AddInstances(Transforms, false, false);
			for (int32 I = 0; I < Transforms.Num(); ++I)
				Component->SetCustomData(I, MakeArrayView(Data.GetData() + I * CustomFloats, CustomFloats));
			Component->MarkRenderStateDirty();
			Chunk.Parts.Add({ Component, Band });
		}
}

UInstancedStaticMeshComponent* ARacingGrass::Take()
{
	if (!Pool.IsEmpty())
	{
		UInstancedStaticMeshComponent* Component = Pool.Pop();
		Component->ClearInstances();
		Component->SetVisibility(true);
		return Component;
	}
	UInstancedStaticMeshComponent* Component = NewObject<UInstancedStaticMeshComponent>(this, NAME_None, RF_Transient);
	Component->SetMobility(EComponentMobility::Movable);
	Component->SetStaticMesh(Tuft);
	Component->SetNumCustomDataFloats(CustomFloats);
	Component->SetCollisionEnabled(ECollisionEnabled::NoCollision);
	Component->SetCanEverAffectNavigation(false);
	Component->SetCastShadow(false);
	// Brins absents de l'éclairage indirect, du ray tracing et des captures de scène (calque dédié de Godot).
	Component->bAffectDynamicIndirectLighting = false;
	Component->bAffectDistanceFieldLighting = false;
	Component->bVisibleInRayTracing = false;
	Component->bVisibleInReflectionCaptures = false;
	Component->bHiddenInSceneCapture = true;
	Component->bReceivesDecals = false;
	Component->BoundsScale = 1.2f;   // élargissement et vent par WPO
	Component->SetupAttachment(GetRootComponent());
	Component->RegisterComponent();
	return Component;
}
