#include "RacingRoadSurface.h"
#include "RacingRoadMesh.h"
#include "RacingHostSubsystem.h"
#include "RacingRender.h"
#include "ProceduralMeshComponent.h"
#include "Engine/GameInstance.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "Misc/CommandLine.h"
#include "Misc/Parse.h"
#include "ShaderCompiler.h"

ARacingRoadSurface::ARacingRoadSurface()
{
	PrimaryActorTick.bCanEverTick = true;
	SetRootComponent(CreateDefaultSubobject<USceneComponent>(TEXT("Root")));
}

void ARacingRoadSurface::BeginPlay()
{
	Super::BeginPlay();
	UMaterialInterface* Base = LoadObject<UMaterialInterface>(nullptr, TEXT("/Game/Generated/Materials/M_RgRoadDebug.M_RgRoadDebug"));
	if (!Base)
	{
		UE_LOG(LogRacingRender, Error, TEXT("RG_ROAD materiau absent : M_RgRoadDebug (tools/unreal/build-materials.ps1)"));
		SetActorTickEnabled(false);
		return;
	}
	Base->EnsureIsComplete();
	if (GShaderCompilingManager) GShaderCompilingManager->FinishAllCompilation();
	int32 DebugMode = 0;
	FParse::Value(FCommandLine::Get(), TEXT("rgroaddebug="), DebugMode);
	for (TObjectPtr<UMaterialInstanceDynamic>* Material : { &MaterialColor, &MaterialSurface, &MaterialNormal })
	{
		*Material = UMaterialInstanceDynamic::Create(Base, this);
		(*Material)->SetScalarParameterValue(TEXT("DebugMode"), static_cast<float>(DebugMode));
	}
}

void ARacingRoadSurface::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	const UGameInstance* Instance = GetGameInstance();
	const URacingHostSubsystem* Host = Instance ? Instance->GetSubsystem<URacingHostSubsystem>() : nullptr;
	rg_road_overlay_info Info;
	if (!Host || !Host->GetRoadOverlay(Info) || Info.ready != 1) return;
	Build(Info);
	SetActorTickEnabled(false);
}

void ARacingRoadSurface::Build(const rg_road_overlay_info& Info)
{
	const TArray<FRacingRoadChunk> Blocks = RacingRoad::BuildChunks(Info.positions, Info.normals, Info.uvs, Info.vertex_count, Info.indices, Info.index_count);
	UMaterialInstanceDynamic* Materials[3] = { MaterialColor, MaterialSurface, MaterialNormal };
	int32 Vertices = 0;
	int32 Triangles = 0;
	float StationMax = 0.f;
	for (const FRacingRoadChunk& Block : Blocks)
	{
		UProceduralMeshComponent* Mesh = NewObject<UProceduralMeshComponent>(this);
		Mesh->SetupAttachment(GetRootComponent());
		Mesh->SetUsingAbsoluteLocation(true);
		Mesh->SetUsingAbsoluteRotation(true);
		Mesh->SetUsingAbsoluteScale(true);
		Mesh->SetCollisionEnabled(ECollisionEnabled::NoCollision);
		Mesh->SetCastShadow(false);
		Mesh->bAffectDistanceFieldLighting = false;
		for (int32 Section = 0; Section < 3; ++Section)
		{
			Mesh->CreateMeshSection(Section, Block.Positions, Block.Triangles, Block.Normals, Block.Uvs, {}, {}, false);
			Mesh->SetMaterial(Section, Materials[Section]);
		}
		Mesh->SetCustomPrimitiveDataFloat(0, Block.BaseStationM);
		Mesh->RegisterComponent();
		Chunks.Add(Mesh);
		Vertices += Block.Positions.Num();
		Triangles += Block.Triangles.Num() / 3;
		for (const FVector2D& Uv : Block.Uvs) StationMax = FMath::Max(StationMax, Block.BaseStationM + static_cast<float>(Uv.X));
	}
	const int32 Ignored = Info.index_count / 3 - Triangles;
	if (Ignored > 0) UE_LOG(LogRacingRender, Warning, TEXT("RG_ROAD triangles ignores=%d (indice hors bornes)"), Ignored);
	UE_LOG(LogRacingRender, Log, TEXT("RG_ROAD calque blocs=%d sommets=%d triangles=%d station_max=%.1f"), Blocks.Num(), Vertices, Triangles, StationMax);
}
