#include "RacingGameStrict.h"
#include "RacingSpray.h"
#include "RacingCarPawn.h"
#include "RacingHostSubsystem.h"
#include "RacingRender.h"
#include "RacingRenderQuality.h"
#include "Camera/PlayerCameraManager.h"
#include "Components/InstancedStaticMeshComponent.h"
#include "Engine/GameInstance.h"
#include "Engine/StaticMesh.h"
#include "Engine/World.h"
#include "Kismet/GameplayStatics.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "ShaderCompiler.h"

namespace
{
	// SprayView.cs : brume.
	constexpr float MistFadeStartM = 100.f, MistFadeEndM = 150.f;
	// Émetteurs : taille du quad de 1 m et opacité au plateau.
	constexpr float BowSizeMinCm = 35.f, BowSizeMaxCm = 70.f, BowOpacity = 0.45f;
	constexpr float JetSizeMinCm = 20.f, JetSizeMaxCm = 45.f, JetOpacity = 0.35f;
	// Brume : quad de 2,5 rayons, opacité (1 - exp(-épaisseur optique)) * 0,8.
	constexpr float MistDiametersPerRadius = 2.5f, MistOpacity = 0.8f;
	constexpr int32 MistFloats = 5;               // centre (cm, monde), diamètre (cm), opacité
	FVector ToVector(const rg_vec3& V) { return FVector(V.x, V.y, V.z); }

	UInstancedStaticMeshComponent* MakeInstances(AActor* Owner, const TCHAR* Name)
	{
		UInstancedStaticMeshComponent* Ism = Owner->CreateDefaultSubobject<UInstancedStaticMeshComponent>(Name);
		Ism->SetMobility(EComponentMobility::Movable);
		Ism->SetCollisionEnabled(ECollisionEnabled::NoCollision);
		Ism->SetCanEverAffectNavigation(false);
		Ism->SetCastShadow(false);
		Ism->bAffectDynamicIndirectLighting = false;
		Ism->bAffectDistanceFieldLighting = false;
		Ism->bVisibleInRayTracing = false;
		Ism->bReceivesDecals = false;
		return Ism;
	}
}

ARacingSpray::ARacingSpray()
{
	PrimaryActorTick.bCanEverTick = true;
	PrimaryActorTick.TickGroup = TG_PostUpdateWork;
	Bow = MakeInstances(this, TEXT("Bow"));
	RootComponent = Bow;
	Jet = MakeInstances(this, TEXT("Jet"));
	Jet->SetupAttachment(Bow);
	Mist = MakeInstances(this, TEXT("Mist"));
	Mist->SetupAttachment(Bow);
}

void ARacingSpray::BeginPlay()
{
	Super::BeginPlay();
	UStaticMesh* Mesh = LoadObject<UStaticMesh>(nullptr, TEXT("/Game/Generated/Meshes/SM_RgQuad.SM_RgQuad"));
	UMaterialInterface* Spray = LoadObject<UMaterialInterface>(nullptr, TEXT("/Game/Generated/Materials/M_RgSpray.M_RgSpray"));
	UMaterialInterface* MistBase = LoadObject<UMaterialInterface>(nullptr, TEXT("/Game/Generated/Materials/M_RgSprayMist.M_RgSprayMist"));
	if (!Mesh || !Spray || !MistBase)
	{
		UE_LOG(LogRacingRender, Error, TEXT("RG_SPRAY SM_RgQuad, M_RgSpray ou M_RgSprayMist absent : tools/unreal/build-materials.ps1"));
		SetActorTickEnabled(false);
		return;
	}
	Spray->EnsureIsComplete();
	MistBase->EnsureIsComplete();
	if (GShaderCompilingManager) GShaderCompilingManager->FinishAllCompilation();   // sinon matériau par défaut tant que les shaders compilent
	auto Instance = [&](UInstancedStaticMeshComponent* Ism, float SizeMin, float SizeMax, float Opacity)
	{
		UMaterialInstanceDynamic* Material = UMaterialInstanceDynamic::Create(Spray, this);
		Materials.Add(Material);
		Material->SetScalarParameterValue(TEXT("TailleMinCm"), SizeMin);
		Material->SetScalarParameterValue(TEXT("TailleMaxCm"), SizeMax);
		Material->SetScalarParameterValue(TEXT("Opacite"), Opacity);
		Ism->SetStaticMesh(Mesh);
		Ism->SetMaterial(0, Material);
	};
	Instance(Bow, BowSizeMinCm, BowSizeMaxCm, BowOpacity);
	Instance(Jet, JetSizeMinCm, JetSizeMaxCm, JetOpacity);
	Mist->SetStaticMesh(Mesh);
	Materials.Add(UMaterialInstanceDynamic::Create(MistBase, this));
	Mist->SetMaterial(0, Materials.Last());
	URacingHostSubsystem* Host = GetGameInstance() ? GetGameInstance()->GetSubsystem<URacingHostSubsystem>() : nullptr;
	TArray<rg_particle_look> Looks;
	if (!Host || Host->CopyParticleLooks(Looks) <= 0)
	{
		UE_LOG(LogRacingRender, Error, TEXT("RG_SPRAY rg_host_particle_looks illisible : aucune gerbe ne sera émise"));
	}
	else
	{
		Feed.Init(*this, Looks);
	}
	Received.Reserve(RG_PARTICLE_SPAWN_CAPACITY);
	Sprays.Reserve(RG_PARTICLE_SPAWN_CAPACITY);
	UE_LOG(LogRacingRender, Log, TEXT("RG_SPRAY pret gerbes=%d brume=%d niagara=%d"), Spray->IsComplete() ? 1 : 0, MistBase->IsComplete() ? 1 : 0, Feed.IsReady() ? 1 : 0);
}

void ARacingSpray::ResetState()
{
	HideMist(0);
}

void ARacingSpray::PushCabinBox(const ARacingCarPawn& Pawn, bool bInterior)
{
	FVector Center, Half;
	Pawn.GetRainRejectBox(Center, Half);
	const FTransform Body = Pawn.GetActorTransform();
	for (UMaterialInstanceDynamic* Material : Materials)
	{
		Material->SetVectorParameterValue(TEXT("CarOrigin"), FLinearColor(Body.TransformPositionNoScale(Center)));
		Material->SetVectorParameterValue(TEXT("CarForward"), FLinearColor(Body.GetUnitAxis(EAxis::X)));
		Material->SetVectorParameterValue(TEXT("CarRight"), FLinearColor(Body.GetUnitAxis(EAxis::Y)));
		Material->SetVectorParameterValue(TEXT("CarUp"), FLinearColor(Body.GetUnitAxis(EAxis::Z)));
		Material->SetVectorParameterValue(TEXT("CarHalf"), bInterior ? FLinearColor(Half) : FLinearColor(0.f, 0.f, 0.f, 0.f));
	}
}

void ARacingSpray::SetPuff(int32 Index, const FVector& PositionCm, float RadiusM, float OpticalDepth, const FVector& Camera)
{
	const float DistanceM = static_cast<float>(FVector::Dist(PositionCm, Camera) / 100.0);
	const float Fade = FMath::Clamp((MistFadeEndM - DistanceM) / (MistFadeEndM - MistFadeStartM), 0.f, 1.f);
	float Alpha = (1.f - FMath::Exp(-OpticalDepth)) * MistOpacity * Fade;
	float Diameter = MistDiametersPerRadius * RadiusM * 100.f;
	FVector3f Centre(PositionCm);
	if (!FMath::IsFinite(Alpha) || !FMath::IsFinite(Diameter) || Centre.ContainsNaN() || Alpha <= 0.f)
	{
		Alpha = 0.f;
		Diameter = 0.f;   // quad dégénéré : rien à dessiner
		Centre = FVector3f::ZeroVector;
	}
	const float Data[MistFloats] = { Centre.X, Centre.Y, Centre.Z, Diameter, Alpha };
	Mist->SetCustomData(Index, MakeArrayView(Data, MistFloats));
	bMistDirty = true;
}

void ARacingSpray::HideMist(int32 From)
{
	const float Data[MistFloats] = {};
	for (int32 I = From; I < FMath::Min(MistShown, Mist->GetInstanceCount()); ++I)
	{
		Mist->SetCustomData(I, MakeArrayView(Data, MistFloats));
		bMistDirty = true;
	}
	MistShown = FMath::Min(MistShown, From);
}

void ARacingSpray::PresentMist(const rg_frame_view& View, const FVector& Camera)
{
	const int32 Count = FMath::Clamp(View.spray_puff_count, 0, FMath::Min(MistCapacity, 512));
	for (int32 K = 0; K < Count; ++K)
	{
		const rg_spray_puff_view& Puff = View.spray_puffs.items[K];
		SetPuff(K, ToVector(Puff.position), Puff.radius_meters, Puff.optical_depth, Camera);
	}
	HideMist(Count);
	MistShown = Count;
}

void ARacingSpray::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	URacingHostSubsystem* Host = GetGameInstance() ? GetGameInstance()->GetSubsystem<URacingHostSubsystem>() : nullptr;
	const rg_frame_view* View = Host ? Host->GetLastView() : nullptr;
	const APlayerCameraManager* Manager = UGameplayStatics::GetPlayerCameraManager(this, 0);
	const ARacingCarPawn* Pawn = Cast<ARacingCarPawn>(UGameplayStatics::GetPlayerPawn(this, 0));
	if (!View || !Manager || !Pawn || !Pawn->IsBuilt()) return;
	const FVector Camera = Manager->GetCameraLocation();
	// Image revenue en arrière (nouveau départ) : ni eau en vol ni masse en attente.
	if (View->tick < LastTick) ResetState();
	LastTick = View->tick;

	const int32 MaxPuffs = RacingRender::MaxMistPuffs();
	if (MaxPuffs != MistCapacity)
	{
		MistCapacity = MaxPuffs;
		MistShown = 0;
		Mist->ClearInstances();
		Mist->SetNumCustomDataFloats(MistFloats);
		TArray<FTransform> Transforms;
		Transforms.Init(FTransform::Identity, MistCapacity);
		Mist->AddInstances(Transforms, false, false);
		Mist->MarkRenderStateDirty();
		bMistDirty = true;
	}
	// Les bornes sont fixes autour du composant (200 m) : il suit la caméra.
	if (FVector::DistSquared(Camera, GetActorLocation()) > FMath::Square(5000.0)) SetActorLocation(Camera);

	PushCabinBox(*Pawn, View->camera.view_index == 2 && View->camera.free_active == 0);

	// Gerbes : particules de l'hôte (toutes voitures), positions et vitesses déjà calculées.
	const int32 Count = Host->CopyParticleSpawns(Received);
	if (Count < 0 && !bReported)
	{
		bReported = true;
		UE_LOG(LogRacingRender, Error, TEXT("RG_SPRAY rg_host_particle_spawns illisible : gerbes absentes de l'image"));
	}
	Sprays.Reset();
	for (const rg_particle_spawn& S : Received)
		if (S.kind == 8 || S.kind == 9) Sprays.Add(S);   // SprayBow, SprayJet
	Feed.Push(Sprays);
	PresentMist(*View, Camera);
	if (bMistDirty)
	{
		bMistDirty = false;
		RacingRender::PushInstanceChanges(*Mist, false);
	}
}
