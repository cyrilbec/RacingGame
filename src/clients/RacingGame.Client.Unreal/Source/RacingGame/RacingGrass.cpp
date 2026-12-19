#include "RacingGameStrict.h"
#include "RacingGrass.h"

#include "RacingHostSubsystem.h"
#include "Engine/GameInstance.h"
#include "RacingRender.h"
#include "RacingRoadSurface.h"
#include "EngineUtils.h"
#include "RacingRenderQuality.h"
#include "Camera/PlayerCameraManager.h"
#include "Components/InstancedStaticMeshComponent.h"
#include "Components/SceneComponent.h"
#include "Engine/StaticMesh.h"
#include "Engine/Texture2D.h"
#include "GameFramework/PlayerController.h"
#include "Materials/MaterialInstanceDynamic.h"

namespace
{
	// Budget propre à Unreal (Godot n'a pas d'ISM). Pavé, marge, ombre, points par côté, pente et ordre des points : décrits par l'hôte (SetPlacement) ; tirages : rg_host_grass_chunk.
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

ARacingGrass::ARacingGrass()
{
	PrimaryActorTick.bCanEverTick = true;
	PrimaryActorTick.TickGroup = TG_PostUpdateWork;   // la caméra de l'image est déjà posée
	USceneComponent* Root = CreateDefaultSubobject<USceneComponent>(TEXT("Racine"));
	Root->SetMobility(EComponentMobility::Static);
	SetRootComponent(Root);
}

void ARacingGrass::SetTuft(UStaticMesh* Mesh) { Tuft = Mesh; }

void ARacingGrass::SetPlacement(float InChunkMeters, float InMarginMeters, float InShadowMeters, int32 InPointsPerSide, float InMinUpNormal, const TArray<int32>& InPointOrder)
{
	Modify();
	ChunkMeters = InChunkMeters;
	ReleaseMarginMeters = InMarginMeters;
	ShadowMeters = InShadowMeters;
	FullPointsPerSide = InPointsPerSide;
	MinUpNormal = InMinUpNormal;
	PointOrder = InPointOrder;
}

void ARacingGrass::SetLayout(float InRadiusMeters, const TArray<float>& InDensityByDistance)
{
	Modify();
	RadiusMeters = InRadiusMeters;
	DensityByDistance = InDensityByDistance;
}

/** Courbe publiée de l'hôte, interpolée linéairement entre ses échantillons réguliers (0 au rayon). */
float ARacingGrass::DensityAt(float Distance) const
{
	if (DensityByDistance.IsEmpty() || RadiusMeters <= 0.f) return 1.f;
	const float At = FMath::Clamp(Distance / RadiusMeters, 0.f, 1.f) * (DensityByDistance.Num() - 1);
	const int32 Low = FMath::Min(FMath::FloorToInt32(At), DensityByDistance.Num() - 1);
	const int32 High = FMath::Min(Low + 1, DensityByDistance.Num() - 1);
	return FMath::Lerp(DensityByDistance[Low], DensityByDistance[High], At - Low);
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
	Prepare();
}

void ARacingGrass::Prepare()
{
	auto ToGodot = [](const FVector3f& P) { return FVector3f(P.Y * 0.01f, P.Z * 0.01f, -P.X * 0.01f); };
	if (!DensityByDistance.IsEmpty())
	{
		// Courbe de densité de l'hôte en texture R32F (N x 1, point par point : le matériau interpole lui-même).
		const int32 Count = DensityByDistance.Num();
		DensityTexture = UTexture2D::CreateTransient(Count, 1, PF_R32_FLOAT);
		if (DensityTexture)
		{
			DensityTexture->SRGB = false;
			DensityTexture->Filter = TF_Nearest;
			DensityTexture->AddressX = TA_Clamp;
			DensityTexture->AddressY = TA_Clamp;
			DensityTexture->NeverStream = true;
			DensityTexture->MipGenSettings = TMGS_NoMipmaps;
			FTexture2DMipMap& Mip = DensityTexture->GetPlatformData()->Mips[0];
			void* Data = Mip.BulkData.Lock(LOCK_READ_WRITE);
			FMemory::Memcpy(Data, DensityByDistance.GetData(), Count * sizeof(float));
			Mip.BulkData.Unlock();
			DensityTexture->UpdateResource();
		}
	}
	for (int32 S = 0; S < Surfaces.Num(); ++S)
	{
		const FRacingGrassSurface& Surface = Surfaces[S];
		UMaterialInstanceDynamic* Material = UMaterialInstanceDynamic::Create(Surface.Material, this);
		if (Material)
		{
			Material->SetScalarParameterValue(TEXT("Radius"), RadiusMeters);
			Material->SetScalarParameterValue(TEXT("DensityCount"), static_cast<float>(DensityByDistance.Num()));
			Material->SetScalarParameterValue(TEXT("DensityBoost"), static_cast<float>(RG_GRASS_DENSITY_BOOST));
			if (DensityTexture) Material->SetTextureParameterValue(TEXT("DensityTable"), DensityTexture);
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
	MaxSurfacesPerCell = 0;
	for (const TPair<FIntPoint, TArray<int32>>& Pair : Cells)
	{
		TBitArray<> Seen(false, Surfaces.Num());
		int32 Distinct = 0;
		for (const int32 Id : Pair.Value)
			if (!Seen[Triangles[Id].Surface]) { Seen[Triangles[Id].Surface] = true; ++Distinct; }
		MaxSurfacesPerCell = FMath::Max(MaxSurfacesPerCell, Distinct);
		if (MaxSurfacesPerCell == Surfaces.Num()) break;
	}
	if (!Tuft) UE_LOG(LogRacingRender, Error, TEXT("RG_GRASS maillage de touffe absent (tools/unreal/build-materials.ps1 puis import-content.ps1)"));
	UE_LOG(LogRacingRender, Log, TEXT("RG_GRASS materiaux=%d triangles=%d paves_possibles=%d uv_touffe=%d"), Surfaces.Num(), Triangles.Num(), Cells.Num(),
		Tuft ? Tuft->GetNumTexCoords(0) : 0);
	Prewarm();
}

void ARacingGrass::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	const APlayerController* Controller = GetWorld() ? GetWorld()->GetFirstPlayerController() : nullptr;
	if (!Tuft || Triangles.IsEmpty() || ChunkMeters <= 0.f || !Controller || !Controller->PlayerCameraManager) return;
	const float Density = RacingRender::GrassDensity();
	if (Density != CurrentDensity) SetDensity(Density);
	if (UsedPoints == 0) return;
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
	const int32 Count = FullPointsPerSide * FullPointsPerSide;
	const bool bOrdered = PointOrder.Num() == Count;
	if (!bOrdered) UE_LOG(LogRacingRender, Error, TEXT("RG_GRASS ordre des points absent ou perime (tools/unreal/prepare.ps1 -Force)"));
	UsedPoints = bOrdered ? FMath::Clamp(FMath::RoundToInt32(Count * Density), 0, Count) : 0;
	Draws.SetNumUninitialized(Count);
	Points.SetNumUninitialized(Count);
	PointUvs.SetNumUninitialized(Count);
	SurfaceAt.SetNumUninitialized(Count);
	UE_LOG(LogRacingRender, Log, TEXT("RG_GRASS densite=%.2f points_par_pave=%d"), Density, UsedPoints);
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
	for (int32 I = 0; I < Count; ++I)
		if (!Fill(Missing[I].Value, Live.Add(Missing[I].Value))) { Live.Remove(Missing[I].Value); return; }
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
		const float Limit = FMath::Min(1.f, DensityAt(Distance) * static_cast<float>(RG_GRASS_DENSITY_BOOST));
		const bool bShadow = Distance < ShadowMeters;
		for (const FRacingGrassChunk::FPart& Part : Pair.Value.Parts)
		{
			const bool bVisible = BandStart[Part.Band] < Limit;
			if (Part.Component->GetVisibleFlag() != bVisible) Part.Component->SetVisibility(bVisible);
			if (bool(Part.Component->CastShadow) != bShadow) Part.Component->SetCastShadow(bShadow);
		}
	}
}

/** Pose les touffes d'un pavé : grille tirée par l'hôte, chaque point sur le triangle le plus haut qui le contient. */
bool ARacingGrass::Fill(const FIntPoint& Cell, FRacingGrassChunk& Chunk)
{
	const UGameInstance* Instance = GetWorld() ? GetWorld()->GetGameInstance() : nullptr;
	const URacingHostSubsystem* Host = Instance ? Instance->GetSubsystem<URacingHostSubsystem>() : nullptr;
	if (!Host || !Host->GrassChunk(Cell.X, Cell.Y, Draws)) return false;
	const int32 Side = FullPointsPerSide, Count = UsedPoints;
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
				const int32 K = J * Side + I;
				const float X = X0 + Draws[K].offset_x_meters, Z = Z0 + Draws[K].offset_z_meters;
				const float A = ((T.B.Z - T.C.Z) * (X - T.C.X) + (T.C.X - T.B.X) * (Z - T.C.Z)) / Denominator;
				const float B = ((T.C.Z - T.A.Z) * (X - T.C.X) + (T.A.X - T.C.X) * (Z - T.C.Z)) / Denominator;
				const float C = 1.f - A - B;
				if (A < 0.f || B < 0.f || C < 0.f) continue;
				const float Y = A * T.A.Y + B * T.B.Y + C * T.C.Y;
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
				const int32 K = PointOrder[Rank];
				if (SurfaceAt[K] != Surface) continue;
				const float Yaw = Draws[K].yaw_rad, Scale = Draws[K].scale;
				const FVector3f& P = Points[K];
				const FVector Root(-100.0 * P.Z, 100.0 * P.X, 100.0 * P.Y);
				Transforms.Emplace(FRotator(0.0, FMath::RadiansToDegrees(Yaw), 0.0), Root, FVector(Scale));
				const float Values[CustomFloats] = { PointUvs[K].X, PointUvs[K].Y, (Rank + 0.5f) / Count, Draws[K].draw,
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
	return true;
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
	// Filet : la réserve dimensionnée au chargement aurait dû suffire.
	if (bPoolReady && RuntimeCreations++ == 0)
		UE_LOG(LogRacingRender, Warning, TEXT("RG_GRASS reserve epuisee : composant cree en course (reserve=%d)"), PoolTarget);
	return MakeComponent();
}

int32 ARacingGrass::MaxChunksInReach() const
{
	if (ChunkMeters <= 0.f) return 0;
	// Caméra dans un pavé de fraction (Fx, Fz) : pavés dont la distance est au plus rayon + marge. Échantillonnage des fractions, avec une marge d'un pas.
	constexpr int32 Steps = 8;
	const float Reach = (RadiusMeters + ReleaseMarginMeters) / ChunkMeters + 1.f / Steps;
	const int32 Span = FMath::CeilToInt32(Reach) + 1;
	auto Gap = [](int32 Offset, float Fraction) { return FMath::Max3(0.f, Offset - Fraction, Fraction - (Offset + 1)); };
	int32 Best = 0;
	for (int32 A = 0; A <= Steps; ++A)
		for (int32 B = 0; B <= Steps; ++B)
		{
			int32 Count = 0;
			for (int32 Z = -Span; Z <= Span; ++Z)
				for (int32 X = -Span; X <= Span; ++X)
				{
					const float Dx = Gap(X, float(A) / Steps), Dz = Gap(Z, float(B) / Steps);
					if (Dx * Dx + Dz * Dz <= Reach * Reach) ++Count;
				}
			Best = FMath::Max(Best, Count);
		}
	return FMath::Min(Best, Cells.Num());
}

void ARacingGrass::Prewarm()
{
	if (!Tuft || Surfaces.IsEmpty() || Cells.IsEmpty() || ChunkMeters <= 0.f) return;
	PoolTarget = MaxChunksInReach() * MaxSurfacesPerCell * Bands;
	const double Start = FPlatformTime::Seconds();
	Pool.Reserve(PoolTarget);
	while (Pool.Num() < PoolTarget)
	{
		UInstancedStaticMeshComponent* Component = MakeComponent();
		Component->SetVisibility(false);
		Pool.Add(Component);
	}
	bPoolReady = true;
	UE_LOG(LogRacingRender, Log, TEXT("RG_GRASS reserve=%d composants (paves<=%d x materiaux<=%d x tranches=%d) ms=%.1f"), PoolTarget,
		MaxChunksInReach(), MaxSurfacesPerCell, Bands, 1000.0 * (FPlatformTime::Seconds() - Start));
}

UInstancedStaticMeshComponent* ARacingGrass::MakeComponent()
{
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
