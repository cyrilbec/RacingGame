#include "RacingGameStrict.h"
#include "RacingRoadSurface.h"
#include "RacingRoadMesh.h"
#include "RacingHostSubsystem.h"
#include "RacingRender.h"
#include "RacingRenderQuality.h"
#include "RacingGroundLook.h"
#include "rg_frame_view.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/Texture2D.h"
#include "EngineUtils.h"
#include "Materials/Material.h"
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
	FParse::Value(FCommandLine::Get(), TEXT("rgroaddebug="), DebugMode);
	// Sections 0 (couleur), 1 (surface), 2 (normale) ; en diagnostic, les trois portent M_RgRoadDebug.
	const TCHAR* Names[3] = { TEXT("M_RgRoadColor"), TEXT("M_RgRoadSurface"), TEXT("M_RgRoadNormal") };
	TObjectPtr<UMaterialInstanceDynamic>* Instances[3] = { &MaterialColor, &MaterialSurface, &MaterialNormal };
	for (int32 Section = 0; Section < 3; ++Section)
	{
		const TCHAR* Name = DebugMode != 0 ? TEXT("M_RgRoadDebug") : Names[Section];
		UMaterialInterface* Base = LoadObject<UMaterialInterface>(nullptr, *FString::Printf(TEXT("/Game/Generated/Materials/%s.%s"), Name, Name));
		if (!Base)
		{
			UE_LOG(LogRacingRender, Error, TEXT("RG_ROAD materiau absent : %s (tools/unreal/build-materials.ps1)"), Name);
			SetActorTickEnabled(false);
			return;
		}
		Base->EnsureIsComplete();
		*Instances[Section] = UMaterialInstanceDynamic::Create(Base, this);
		(*Instances[Section])->SetScalarParameterValue(TEXT("DebugMode"), static_cast<float>(DebugMode));
	}
	if (GShaderCompilingManager) GShaderCompilingManager->FinishAllCompilation();
	BlackTexture = FRacingRoadTextures::CreateBlack();
}

void ARacingRoadSurface::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	const UGameInstance* Instance = GetGameInstance();
	const URacingHostSubsystem* Host = Instance ? Instance->GetSubsystem<URacingHostSubsystem>() : nullptr;
	if (!Host) return;
	if (!bBuilt)
	{
		rg_road_overlay_info Info;
		if (!Host->GetRoadOverlay(Info) || Info.ready != 1) return;
		Overlay = Info;
		Build(Info);
		bBuilt = true;
	}
	const rg_frame_view* View = Host->GetLastView();
	if (!View) return;
	Textures.Update(*Host, *View, Overlay, DeltaSeconds);
	if (Textures.Rubber) RubberTexture = Textures.Rubber;
	if (Textures.Water) WaterTexture = Textures.Water;
	// Herbe écrasée et ornières : relues par révision, posées sur le sol (les brins les lisent par GetFields).
	Fields.Update(*Host, *View, DeltaSeconds);
	if (Fields.Grass) GrassFieldTexture = Fields.Grass;
	if (Fields.Ruts) RutFieldTexture = Fields.Ruts;
	if (!bGroundBound) BindGround();
	for (UMaterialInstanceDynamic* Material : GroundMaterials) Fields.Apply(Material, true);
	WriteParameters(*View);
}

void ARacingRoadSurface::BindGround()
{
	bGroundBound = true;
	UWorld* World = GetWorld();
	if (!World) return;
	TMap<UMaterialInterface*, UMaterialInstanceDynamic*> Bound;
	int32 Slots = 0;
	for (TActorIterator<AActor> It(World); It; ++It)
	{
		TArray<UStaticMeshComponent*> Meshes;
		It->GetComponents<UStaticMeshComponent>(Meshes);
		for (UStaticMeshComponent* Mesh : Meshes)
		{
			for (int32 Slot = 0; Slot < Mesh->GetNumMaterials(); ++Slot)
			{
				UMaterialInterface* Source = Mesh->GetMaterial(Slot);
				// Matériaux scannés (plan 86) : le jumeau <MI>_Scan remplace <MI> quand le réglage est actif ; même maître M_RgGroundSimple.
				Source = RacingRender::ChooseGroundMaterial(Source);
				const UMaterial* Master = Source ? Source->GetMaterial() : nullptr;
				if (!Master || Master->GetName() != TEXT("M_RgGroundSimple")) continue;
				UMaterialInstanceDynamic*& Instance = Bound.FindOrAdd(Source);
				if (!Instance)
				{
					Instance = UMaterialInstanceDynamic::Create(Source, this);
					GroundMaterials.Add(Instance);
				}
				Mesh->SetMaterial(Slot, Instance);
				++Slots;
			}
		}
	}
	UE_LOG(LogRacingRender, Log, TEXT("RG_GROUND champs : %d materiau(x) de sol dynamique(s), %d emplacement(s)"), GroundMaterials.Num(), Slots);
}

void ARacingRoadSurface::WriteParameters(const rg_frame_view& View)
{
	const float Wetness = FMath::Clamp(View.weather.look.off_road_wetness, 0.f, 1.f);
	const float RainDensity = FMath::Clamp(View.weather.hud_intensity_percent / 100.f, 0.f, 1.f);
	UTexture2D* Rubber = Textures.bHasRubber && RubberTexture ? RubberTexture.Get() : BlackTexture.Get();
	UTexture2D* Water = Textures.bHasWater && WaterTexture ? WaterTexture.Get() : BlackTexture.Get();
	const FLinearColor RubberGrid(static_cast<float>(Overlay.rubber_station_cells), static_cast<float>(Overlay.rubber_lateral_cells),
		static_cast<float>(Overlay.rubber_width), Overlay.rubber_half_width_m);
	const FLinearColor WaterGrid(static_cast<float>(Overlay.water_station_cells), static_cast<float>(Overlay.water_lateral_cells),
		static_cast<float>(Overlay.water_width), Overlay.water_half_width_m);
	const FLinearColor WaterLook(Overlay.water_wetness_reference_m, Wetness, RainDensity, 0.f);
	// RippleQuality (w) et Effects suivent le préréglage posé par RacingRender::ApplyQuality (contrat-pluie.md).
	const FLinearColor Flags(Textures.bHasRubber ? 1.f : 0.f, Textures.bHasWater ? 1.f : 0.f, static_cast<float>(DebugMode),
		static_cast<float>(RacingRender::RippleQuality()));
	const float Effects = static_cast<float>(RacingRender::RoadEffects());
	UMaterialInstanceDynamic* Materials[3] = { MaterialColor, MaterialSurface, MaterialNormal };
	for (UMaterialInstanceDynamic* Material : Materials)
	{
		if (!Material) continue;
		Material->SetTextureParameterValue(TEXT("RubberTex"), Rubber);
		Material->SetTextureParameterValue(TEXT("WaterTex"), Water);
		Material->SetScalarParameterValue(TEXT("RoadLength"), Overlay.road_length_m);
		Material->SetVectorParameterValue(TEXT("RubberGrid"), RubberGrid);
		Material->SetVectorParameterValue(TEXT("WaterGrid"), WaterGrid);
		Material->SetVectorParameterValue(TEXT("WaterLook"), WaterLook);
		Material->SetVectorParameterValue(TEXT("Flags"), Flags);
		Material->SetScalarParameterValue(TEXT("Effects"), Effects);
	}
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
