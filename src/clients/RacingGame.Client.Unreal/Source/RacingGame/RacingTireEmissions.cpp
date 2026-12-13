#include "RacingGameStrict.h"
#include "RacingTireEmissions.h"
#include "RacingHostSubsystem.h"
#include "RacingRender.h"
#include "RacingTireSmoke.h"
#include "Camera/PlayerCameraManager.h"
#include "Components/SceneComponent.h"
#include "Engine/GameInstance.h"
#include "Kismet/GameplayStatics.h"
#include "Misc/CommandLine.h"
#include "Misc/Parse.h"

ARacingTireEmissions::ARacingTireEmissions()
{
	PrimaryActorTick.bCanEverTick = true;
	PrimaryActorTick.TickGroup = TG_PostUpdateWork;
	RootComponent = CreateDefaultSubobject<USceneComponent>(TEXT("Root"));
	Received.Reserve(RG_PARTICLE_SPAWN_CAPACITY);
	Tires.Reserve(RG_PARTICLE_SPAWN_CAPACITY);
}

void ARacingTireEmissions::BeginPlay()
{
	Super::BeginPlay();
	URacingHostSubsystem* Host = GetGameInstance() ? GetGameInstance()->GetSubsystem<URacingHostSubsystem>() : nullptr;
	TArray<rg_particle_look> Looks;
	if (!Host || Host->CopyParticleLooks(Looks) <= 0)
	{
		UE_LOG(LogRacingRender, Error, TEXT("RG_NIAGARA table d'apparences de l'hôte illisible"));
		SetActorTickEnabled(false);
		return;
	}
	if (!Feed.Init(*this, Looks))
	{
		SetActorTickEnabled(false);   // « RG_NIAGARA absent » déjà journalisé : tools/unreal/build-materials.ps1
		return;
	}
	FParse::Value(FCommandLine::Get(), TEXT("rgtiresmoke="), ForcedKgPerSecond);
	const RacingRender::FTireSmokeOptions Smoke = RacingRender::TireSmokeOptions();
	UE_LOG(LogRacingRender, Log, TEXT("RG_TIRE pret emissions=Niagara fumee persistance=%d eclairage=%d mouvement=%d emission=%d texture=%d force=%.4f"),
		Smoke.LifeSeconds, Smoke.Shading, Smoke.Motion, Smoke.Emission, Smoke.Detail, ForcedKgPerSecond);
}

void ARacingTireEmissions::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	URacingHostSubsystem* Host = GetGameInstance() ? GetGameInstance()->GetSubsystem<URacingHostSubsystem>() : nullptr;
	const APlayerCameraManager* Manager = UGameplayStatics::GetPlayerCameraManager(this, 0);
	if (!Host || !Manager || !Feed.IsReady()) return;
	// Les bornes sont fixes autour du composant (200 m) : il suit la caméra.
	const FVector Camera = Manager->GetCameraLocation();
	if (FVector::DistSquared(Camera, GetActorLocation()) > FMath::Square(5000.0)) SetActorLocation(Camera);

	Host->CopyParticleSpawns(Received);
	Tires.Reset();
	for (const rg_particle_spawn& S : Received)
		if ((S.car == 0 && S.kind <= LastTireKind) || (S.car == WorldCar && S.kind == DebrisKind)) Tires.Add(S);   // éclats de bord de piste : flux monde, sans voiture ni roue
	if (const rg_frame_view* View = Host->GetLastView())
	{
		const rg_session_info* Info = Host->GetSessionInfo();
		if (ForcedKgPerSecond > 0.f) AddForcedSmoke(*View, Info ? Info->vehicle.wheel_radius_m * 100.f : 33.f, DeltaSeconds);
		const RacingRender::FTireSmokeOptions Smoke = RacingRender::TireSmokeOptions();
		const rg_vec3& V = View->spray_cars.items[0].velocity;
		RacingRender::SpreadTireSmoke(Tires, FVector(V.x, V.y, V.z) * 100.0, DeltaSeconds, Smoke.Emission);
		if (UNiagaraComponent* Component = Feed.GetComponent()) RacingRender::UpdateTireSmokeMotion(*Component, *View, Smoke);
	}
	Feed.Push(Tires);
}

void ARacingTireEmissions::AddForcedSmoke(const rg_frame_view& View, float RadiusCm, float DeltaSeconds)
{
	// Masse d'une bouffée de gomme : EffectsPublisher.RubberSmokeParticleKg.
	ForcedPending += ForcedKgPerSecond / 0.00015f * FMath::Min(DeltaSeconds, 0.05f);
	const int32 Count = FMath::FloorToInt32(ForcedPending);
	ForcedPending -= Count;
	for (int32 Wheel = 2; Wheel < 4; ++Wheel)
		for (int32 I = 0; I < Count; ++I)
		{
			FRandomStream Random(static_cast<int32>(++ForcedSeed));
			rg_particle_spawn S = {};
			S.position = View.wheels.items[Wheel].hub.position;
			S.position.z -= RadiusCm;
			S.velocity.x = Random.FRandRange(-180.f, 180.f);
			S.velocity.y = Random.FRandRange(-180.f, 180.f);
			S.velocity.z = Random.FRandRange(20.f, 160.f);
			S.scale = 1.f;
			S.seed = Random.GetUnsignedInt();
			S.wheel = static_cast<uint8>(Wheel);
			Tires.Add(S);
		}
}
