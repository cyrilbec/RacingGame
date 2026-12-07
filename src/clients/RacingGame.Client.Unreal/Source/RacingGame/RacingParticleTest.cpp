#include "RacingGameStrict.h"
#include "RacingParticleTest.h"
#include "RacingRender.h"
#include "Camera/PlayerCameraManager.h"
#include "Components/InstancedStaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "Engine/World.h"
#include "Kismet/GameplayStatics.h"
#include "Materials/MaterialInterface.h"
#include "Misc/CommandLine.h"

namespace
{
	constexpr float Rate = 1000.f;        // particules par seconde
	constexpr float Life = 1.2f;          // s
	constexpr int32 Capacity = 1500;      // Rate × Life, avec marge
	constexpr float AheadCm = 600.f;      // devant la caméra
	constexpr float BelowCm = 90.f;       // sous la caméra (vue « depart » : près du sol)
}

ARacingParticleTest::ARacingParticleTest()
{
	PrimaryActorTick.bCanEverTick = true;
	PrimaryActorTick.TickGroup = TG_PostUpdateWork;
	Quads = CreateDefaultSubobject<UInstancedStaticMeshComponent>(TEXT("Quads"));
	Quads->SetMobility(EComponentMobility::Movable);
	Quads->SetCollisionEnabled(ECollisionEnabled::NoCollision);
	Quads->SetCanEverAffectNavigation(false);
	Quads->SetCastShadow(false);
	Quads->bAffectDynamicIndirectLighting = false;
	Quads->bAffectDistanceFieldLighting = false;
	Quads->bVisibleInRayTracing = false;
	Quads->bReceivesDecals = false;
	RootComponent = Quads;
}

bool ARacingParticleTest::IsRequested()
{
	int32 Value = 0;
	return FParse::Value(FCommandLine::Get(), TEXT("-rgparticletest="), Value) && Value != 0;
}

void ARacingParticleTest::BeginPlay()
{
	Super::BeginPlay();
	UStaticMesh* Mesh = LoadObject<UStaticMesh>(nullptr, TEXT("/Game/Generated/Meshes/SM_RgQuad.SM_RgQuad"));
	UMaterialInterface* Material = LoadObject<UMaterialInterface>(nullptr, TEXT("/Game/Generated/Materials/M_RgParticleDebug.M_RgParticleDebug"));
	if (!Mesh || !Material)
	{
		UE_LOG(LogRacingRender, Error, TEXT("RG_PARTICLES SM_RgQuad ou M_RgParticleDebug absent : tools/unreal/build-materials.ps1"));
		return;
	}
	Quads->SetStaticMesh(Mesh);
	Quads->SetMaterial(0, Material);
	Pool.Init(Quads, Capacity);
	UE_LOG(LogRacingRender, Log, TEXT("RG_PARTICLES essai instances=%d rayon_bornes_cm=%.0f"), Quads->GetInstanceCount(), Mesh->GetBounds().SphereRadius);
}

void ARacingParticleTest::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	const APlayerCameraManager* Camera = UGameplayStatics::GetPlayerCameraManager(this, 0);
	if (!Camera || !Quads->GetStaticMesh()) return;
	const FRotator Yaw(0.0, Camera->GetCameraRotation().Yaw, 0.0);
	const FVector Forward = Yaw.Vector();
	const FVector Right = FRotationMatrix(Yaw).GetUnitAxis(EAxis::Y);
	const FVector Source = Camera->GetCameraLocation() + Forward * AheadCm - FVector(0.0, 0.0, BelowCm);
	// Les bornes sont fixes autour du composant : il suit la source, sans effet sur les particules (positions monde).
	if (FVector::DistSquared(Source, GetActorLocation()) > FMath::Square(5000.0)) SetActorLocation(Source);

	// Une image longue n'émet pas plus d'un dixième de seconde de particules.
	Pending = FMath::Min(Pending + Rate * DeltaSeconds, Rate * 0.1f);
	const int32 Count = FMath::FloorToInt(Pending);
	Pending -= Count;
	const float Now = GetWorld()->GetTimeSeconds();
	for (int32 I = 0; I < Count; ++I)
	{
		// Jet incliné vers la droite de la caméra : la gravité dessine l'arc.
		const FVector Velocity = Right * Random.FRandRange(100.f, 220.f) + Forward * Random.FRandRange(-40.f, 40.f)
			+ FVector(0.0, 0.0, Random.FRandRange(380.f, 480.f));
		FRacingParticle P;
		P.Origin = FVector3f(Source - Right * 100.0);
		P.Velocity = FVector3f(Velocity);
		P.BirthTime = Now - DeltaSeconds * (I + 0.5f) / Count;   // naissances réparties dans l'image
		P.Life = Life;
		Pool.Emit(P);
	}
	Pool.Flush();
}
