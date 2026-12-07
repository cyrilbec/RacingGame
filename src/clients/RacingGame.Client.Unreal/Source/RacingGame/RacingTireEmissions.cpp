#include "RacingGameStrict.h"
#include "RacingTireEmissions.h"
#include "RacingHostSubsystem.h"
#include "RacingRender.h"
#include "Camera/PlayerCameraManager.h"
#include "Components/SceneComponent.h"
#include "Engine/GameInstance.h"
#include "Kismet/GameplayStatics.h"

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
	UE_LOG(LogRacingRender, Log, TEXT("RG_TIRE pret emissions=Niagara"));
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
		if (S.car == 0 && S.kind <= LastTireKind) Tires.Add(S);
	Feed.Push(Tires);
}
