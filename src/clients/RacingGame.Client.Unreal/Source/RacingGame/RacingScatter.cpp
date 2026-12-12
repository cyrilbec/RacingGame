#include "RacingGameStrict.h"
#include "RacingScatter.h"
#include "RacingHostSubsystem.h"
#include "RacingHostSettings.h"
#include "Components/InstancedStaticMeshComponent.h"
#include "Engine/GameInstance.h"
#include "Engine/StaticMesh.h"
#include "Materials/MaterialInstanceDynamic.h"

namespace
{
	TAutoConsoleVariable<int32> CVarScatter(TEXT("rg.Scatter"), 1,
		TEXT("Billes et debris de bord de piste (instances publiees par l'hote) : 1 actif (defaut), 0 coupe."), ECVF_Default);

	// Format du contenu : voir l'éditeur de dispersion de l'hôte (Host/Presentation) et RG_ROAD_TEXTURE_SCATTER (rg_host.h).
	constexpr int32 HeaderBytes = 32, ChunkBytes = 48, MarbleFloats = 12, DebrisFloats = 16;
	constexpr float SphereDiameterCm = 100.f;   // /Engine/BasicShapes/Sphere

	template <typename T> T ReadAt(const uint8* Data, int32 Offset) { T Value; FMemory::Memcpy(&Value, Data + Offset, sizeof(T)); return Value; }
}

ARacingScatter::ARacingScatter()
{
	PrimaryActorTick.bCanEverTick = true;
	PrimaryActorTick.TickGroup = TG_PostPhysics;
	USceneComponent* Root = CreateDefaultSubobject<USceneComponent>(TEXT("Root"));
	SetRootComponent(Root);
	static ConstructorHelpers::FObjectFinder<UStaticMesh> SphereFinder(TEXT("/Engine/BasicShapes/Sphere.Sphere"));
	if (SphereFinder.Succeeded()) Sphere = SphereFinder.Object;
	static ConstructorHelpers::FObjectFinder<UMaterialInterface> BasicFinder(TEXT("/Engine/BasicShapes/BasicShapeMaterial.BasicShapeMaterial"));
	if (BasicFinder.Succeeded()) MarbleMaterial = DebrisMaterial = BasicFinder.Object;
}

bool ARacingScatter::EffectOn() { return CVarScatter.GetValueOnGameThread() != 0; }

FTransform ARacingScatter::GrainTransform(const float* Rows)
{
	// Rows : bx.X by.X bz.X cx / bx.Y by.Y bz.Y cy / bx.Z by.Z bz.Z cz ; le maillage fait 1 m de diamètre pour 100 uu, la base est en cm.
	const float S = 1.f / SphereDiameterCm;
	FMatrix M(FPlane(Rows[0] * S, Rows[4] * S, Rows[8] * S, 0.f), FPlane(Rows[1] * S, Rows[5] * S, Rows[9] * S, 0.f),
		FPlane(Rows[2] * S, Rows[6] * S, Rows[10] * S, 0.f), FPlane(Rows[3], Rows[7], Rows[11], 1.f));
	return FTransform(M);
}

ARacingScatter::FSlot& ARacingScatter::NewSlot()
{
	FSlot Slot;
	for (int32 Kind = 0; Kind < 2; ++Kind)
	{
		UInstancedStaticMeshComponent* C = NewObject<UInstancedStaticMeshComponent>(this, *FString::Printf(TEXT("Scatter_%d_%d"), Slots.Num(), Kind));
		C->SetMobility(EComponentMobility::Movable);
		C->SetStaticMesh(Sphere);
		if (UMaterialInterface* Material = Kind == 0 ? MarbleMaterial.Get() : DebrisMaterial.Get()) C->SetMaterial(0, Material);
		C->SetCollisionEnabled(ECollisionEnabled::NoCollision);
		C->SetCastShadow(false);
		C->bAffectDistanceFieldLighting = false;
		C->NumCustomDataFloats = Kind == 0 ? 0 : 3;   // teinte du débris (RGB), lue par un matériau de débris si présent
		C->SetupAttachment(GetRootComponent());
		C->RegisterComponent();
		Components.Add(C);
		(Kind == 0 ? Slot.Marbles : Slot.Debris) = C;
	}
	return Slots.Add_GetRef(Slot);
}

int32 ARacingScatter::Apply(const TArray<uint8>& Blob)
{
	const uint8* Data = Blob.GetData();
	TSet<int32> Seen;
	int32 Instances = 0;
	if (Blob.Num() >= HeaderBytes)
	{
		const int32 Chunks = ReadAt<int32>(Data, 4), Marbles = ReadAt<int32>(Data, 8);
		const int32 MarbleStart = HeaderBytes + Chunks * ChunkBytes, DebrisStart = MarbleStart + Marbles * MarbleFloats * 4;
		for (int32 c = 0; c < Chunks && MarbleStart <= Blob.Num(); ++c)
		{
			const int32 Row = HeaderBytes + c * ChunkBytes;
			const int32 Chunk = ReadAt<int32>(Data, Row);
			const int32 MarbleFirst = ReadAt<int32>(Data, Row + 4), MarbleCount = ReadAt<int32>(Data, Row + 8);
			const int32 DebrisFirst = ReadAt<int32>(Data, Row + 12), DebrisCount = ReadAt<int32>(Data, Row + 16);
			const uint64 Hash = ReadAt<uint64>(Data, Row + 24);
			Seen.Add(Chunk);
			Instances += MarbleCount + DebrisCount;
			const int32* Known = Live.Find(Chunk);
			if (Known && Slots[*Known].Hash == Hash) continue;   // grains inchangés
			int32 Index;
			if (Known) Index = *Known;
			else if (Free.Num() > 0) Index = Free.Pop();
			else { NewSlot(); Index = Slots.Num() - 1; }
			Live.Add(Chunk, Index);
			FSlot& Slot = Slots[Index];
			Slot.Hash = Hash;
			Slot.bUsed = true;
			Slot.Marbles->ClearInstances();
			Slot.Debris->ClearInstances();
			Slot.Marbles->SetVisibility(MarbleCount > 0);
			Slot.Debris->SetVisibility(DebrisCount > 0);
			for (int32 i = 0; i < MarbleCount; ++i)
				Slot.Marbles->AddInstance(GrainTransform(reinterpret_cast<const float*>(Data + MarbleStart + (MarbleFirst + i) * MarbleFloats * 4)), true);
			for (int32 i = 0; i < DebrisCount; ++i)
			{
				const float* F = reinterpret_cast<const float*>(Data + DebrisStart + (DebrisFirst + i) * DebrisFloats * 4);
				const int32 Instance = Slot.Debris->AddInstance(GrainTransform(F), true);
				Slot.Debris->SetCustomDataValue(Instance, 0, F[12]); Slot.Debris->SetCustomDataValue(Instance, 1, F[13]); Slot.Debris->SetCustomDataValue(Instance, 2, F[14]);
			}
		}
	}
	TArray<int32> Gone;
	for (const TPair<int32, int32>& Pair : Live) if (!Seen.Contains(Pair.Key)) Gone.Add(Pair.Key);
	for (int32 Chunk : Gone)
	{
		const int32 Index = Live.FindAndRemoveChecked(Chunk);
		Slots[Index].Marbles->ClearInstances(); Slots[Index].Debris->ClearInstances();
		Slots[Index].Hash = 0; Slots[Index].bUsed = false;
		Free.Add(Index);
	}
	return Instances;
}

void ARacingScatter::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	const bool bOn = EffectOn();
	if (bOn != bShown) { bShown = bOn; SetActorHiddenInGame(!bOn); }
	if (!bOn) return;
	UGameInstance* Instance = GetGameInstance();
	URacingHostSubsystem* Host = Instance ? Instance->GetSubsystem<URacingHostSubsystem>() : nullptr;
	const rg_frame_view* View = Host ? Host->GetLastView() : nullptr;
	if (!View || View->scatter.revision == Revision) return;
	Revision = View->scatter.revision;
	TArray<uint8> Blob;
	if (Revision == 0 || Host->CopyRoadTexture(RG_ROAD_TEXTURE_SCATTER, Blob) <= 0) Blob.Reset();
	Apply(Blob);
}
