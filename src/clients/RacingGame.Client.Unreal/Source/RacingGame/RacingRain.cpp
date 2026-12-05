#include "RacingRain.h"
#include "RacingCarPawn.h"
#include "RacingCloudField.h"
#include "RacingEnvironment.h"
#include "RacingRender.h"
#include "RacingRenderQuality.h"
#include "Camera/PlayerCameraManager.h"
#include "Components/InstancedStaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "Engine/World.h"
#include "Kismet/GameplayStatics.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "ShaderCompiler.h"

namespace
{
	constexpr float BoxCm = 3000.f;                            // RainParticles.BoxMeters (le contrat disait 40 m : densité 2,4 fois moindre)
	constexpr float FallCmPerS = 900.f;
	constexpr float MinLife = 0.12f, MaxLife = 3.5f;           // RainParticles.cs
	constexpr float FullRateMmPerHour = 50.f;
	constexpr double MaxCameraCmPerS = 15000.0;                // au-delà : saut de caméra

	FVector DropVelocity()
	{
		// Vent des nuages (RacingEnvironment.cpp) : l'air va vers l'azimut dans le repère Unreal (x, y).
		const float Azimuth = FMath::DegreesToRadians(FRacingCloudField::WindAzimuthDegrees);
		const float Wind = FRacingCloudField::WindSpeed * 100.f;
		return FVector(FMath::Cos(Azimuth) * Wind, FMath::Sin(Azimuth) * Wind, -FallCmPerS);
	}
}

ARacingRain::ARacingRain()
{
	PrimaryActorTick.bCanEverTick = true;
	PrimaryActorTick.TickGroup = TG_PostUpdateWork;
	Drops = CreateDefaultSubobject<UInstancedStaticMeshComponent>(TEXT("Drops"));
	Drops->SetMobility(EComponentMobility::Movable);
	Drops->SetCollisionEnabled(ECollisionEnabled::NoCollision);
	Drops->SetCanEverAffectNavigation(false);
	Drops->SetCastShadow(false);
	Drops->bAffectDynamicIndirectLighting = false;
	Drops->bAffectDistanceFieldLighting = false;
	Drops->bVisibleInRayTracing = false;
	Drops->bReceivesDecals = false;
	RootComponent = Drops;
}

void ARacingRain::BeginPlay()
{
	Super::BeginPlay();
	UStaticMesh* Mesh = LoadObject<UStaticMesh>(nullptr, TEXT("/Game/Generated/Meshes/SM_RgQuad.SM_RgQuad"));
	UMaterialInterface* Base = LoadObject<UMaterialInterface>(nullptr, TEXT("/Game/Generated/Materials/M_RgRain.M_RgRain"));
	if (!Mesh || !Base)
	{
		UE_LOG(LogRacingRender, Error, TEXT("RG_RAIN SM_RgQuad ou M_RgRain absent : tools/unreal/build-materials.ps1"));
		SetActorTickEnabled(false);
		return;
	}
	Base->EnsureIsComplete();
	if (GShaderCompilingManager) GShaderCompilingManager->FinishAllCompilation();   // sinon matériau par défaut (invisible ici) tant que les shaders compilent
	Material = UMaterialInstanceDynamic::Create(Base, this);
	Drops->SetStaticMesh(Mesh);
	Drops->SetMaterial(0, Material);
	UE_LOG(LogRacingRender, Log, TEXT("RG_RAIN pret blend=%d complet=%d"), (int32)Base->GetBlendMode(), Base->IsComplete() ? 1 : 0);
}

void ARacingRain::EmitDrop(const FVector& Camera, const FVector& CameraVelocity, float Life, float Age, float Now)
{
	const FVector Velocity = DropVelocity();
	const float Half = BoxCm * 0.5f;
	const FVector InBox(Random.FRandRange(-Half, Half), Random.FRandRange(-Half, Half), Random.FRandRange(-Half, Half));
	FRacingParticle P;
	P.Origin = FVector3f(Camera + InBox + CameraVelocity * (Life * 0.5f - Age) - Velocity * (Life * 0.5f));
	P.Velocity = FVector3f(Velocity);
	P.BirthTime = Now - Age;
	P.Life = Life;
	Pool.Emit(P);
}

void ARacingRain::PushCarBox()
{
	const ARacingCarPawn* Pawn = Cast<ARacingCarPawn>(UGameplayStatics::GetPlayerPawn(this, 0));
	if (!Pawn || !Pawn->IsBuilt()) return;   // demi-tailles nulles du matériau : rien de masqué
	FVector Center, Half;
	Pawn->GetRainRejectBox(Center, Half);
	const FTransform Body = Pawn->GetActorTransform();
	Material->SetVectorParameterValue(TEXT("CarOrigin"), FLinearColor(Body.TransformPositionNoScale(Center)));
	Material->SetVectorParameterValue(TEXT("CarForward"), FLinearColor(Body.GetUnitAxis(EAxis::X)));
	Material->SetVectorParameterValue(TEXT("CarRight"), FLinearColor(Body.GetUnitAxis(EAxis::Y)));
	Material->SetVectorParameterValue(TEXT("CarUp"), FLinearColor(Body.GetUnitAxis(EAxis::Z)));
	Material->SetVectorParameterValue(TEXT("CarHalf"), FLinearColor(Half));
}

void ARacingRain::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	const APlayerCameraManager* Manager = UGameplayStatics::GetPlayerCameraManager(this, 0);
	if (!Manager || !Env || !Material) return;
	const FVector Camera = Manager->GetCameraLocation();
	FVector CameraVelocity = bHasCamera && DeltaSeconds > 1e-4f ? (Camera - LastCamera) / DeltaSeconds : FVector::ZeroVector;
	bool bRefill = !bHasCamera;
	if (CameraVelocity.SizeSquared() > FMath::Square(MaxCameraCmPerS))
	{
		CameraVelocity = FVector::ZeroVector;
		bRefill = true;
	}
	LastCamera = Camera;
	bHasCamera = true;

	const int32 MaxDrops = RacingRender::MaxRainDrops();
	if (MaxDrops != Capacity)
	{
		Capacity = MaxDrops;
		Pool.Init(Drops, Capacity);
		bRefill = true;
	}
	const float Intensity = FMath::Clamp(Env->GetRainRateMmPerHour() / FullRateMmPerHour, 0.f, 1.f);
	const int32 Active = FMath::RoundToInt(Capacity * Intensity);
	// Les bornes sont fixes autour du composant (200 m) : il suit la caméra.
	if (FVector::DistSquared(Camera, GetActorLocation()) > FMath::Square(5000.0)) SetActorLocation(Camera);
	if (Active == 0)
	{
		LastActive = 0;
		Pending = 0.f;
		return;
	}
	PushCarBox();
	// Traînées le long de l'air relatif à la caméra (flou de mouvement, comme RainParticles.cs) : longues et inclinées en roulant.
	// Lissée sur ~0,1 s : les à-coups de la caméra (secousses, images irrégulières) ne font pas tourner les traînées.
	StreakVelocity = bRefill ? CameraVelocity : FMath::Lerp(StreakVelocity, CameraVelocity, 1.f - FMath::Exp(-10.f * DeltaSeconds));
	Material->SetVectorParameterValue(TEXT("CameraVelocity"), FLinearColor(StreakVelocity));

	const float RelativeSpeed = static_cast<float>((DropVelocity() - CameraVelocity).Size());
	const float Life = FMath::Clamp(BoxCm / FMath::Max(RelativeSpeed, 1.f), MinLife, MaxLife);
	const float Now = GetWorld()->GetTimeSeconds();
	if (bRefill || LastActive == 0)
	{
		// Début de pluie ou saut de caméra : boîte remplie d'un coup, la plus vieille goutte écrite en premier.
		for (int32 I = 0; I < Active; ++I) EmitDrop(Camera, CameraVelocity, Life, Life * (Active - I - 0.5f) / Active, Now);
		Pending = 0.f;
		UE_LOG(LogRacingRender, Log, TEXT("RG_RAIN gouttes=%d max=%d intensite=%.2f vie_s=%.2f"), Active, Capacity, Intensity, Life);
	}
	else
	{
		const float Rate = Active / Life;
		Pending = FMath::Min(Pending + Rate * DeltaSeconds, Rate * 0.1f);
		const int32 Count = FMath::FloorToInt(Pending);
		Pending -= Count;
		for (int32 I = 0; I < Count; ++I) EmitDrop(Camera, CameraVelocity, Life, DeltaSeconds * (Count - I - 0.5f) / Count, Now);
	}
	LastActive = Active;
	Pool.Flush();
}
