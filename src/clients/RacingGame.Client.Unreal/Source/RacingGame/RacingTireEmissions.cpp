#include "RacingGameStrict.h"
#include "RacingTireEmissions.h"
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
	// VehicleTireEmissions.cs : masses par particule (kg), durées de vie (s, réduites au hasard de 30 % au plus), dispersions.
	constexpr float SmokeLife = 1.8f, SteamLife = 1.0f, DustLife = 4.0f, DebrisLife = 1.8f, LifeRandomness = 0.3f;
	constexpr float PuffSpread = 0.35f, SteamSpread = 0.25f, SpeedFloorMps = 1.5f;
	constexpr float TreadHalfWidthM = 0.16f;   // TreadHalfWidth + 0,03 pour les grains
	// Les nombres de particules viennent de view.effects.spawns (hôte) ; le client ne garde que la répartition des bassins.
	constexpr int32 SmokeShare = 50, SteamShare = 10, DustShare = 25;   // part du nombre maximal du préréglage ; débris le reste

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

ARacingTireEmissions::ARacingTireEmissions()
{
	PrimaryActorTick.bCanEverTick = true;
	PrimaryActorTick.TickGroup = TG_PostUpdateWork;
	Parts[SmokeKind] = MakeInstances(this, TEXT("Smoke"));
	RootComponent = Parts[SmokeKind];
	Parts[SteamKind] = MakeInstances(this, TEXT("Steam"));
	Parts[DustKind] = MakeInstances(this, TEXT("Dust"));
	Parts[DebrisKind] = MakeInstances(this, TEXT("Debris"));
	for (int32 K = SteamKind; K < KindCount; ++K) Parts[K]->SetupAttachment(Parts[SmokeKind]);
}

void ARacingTireEmissions::BeginPlay()
{
	Super::BeginPlay();
	UStaticMesh* Mesh = LoadObject<UStaticMesh>(nullptr, TEXT("/Game/Generated/Meshes/SM_RgQuad.SM_RgQuad"));
	const TCHAR* Names[KindCount] = {
		TEXT("/Game/Generated/Materials/M_RgTireSmoke.M_RgTireSmoke"),
		TEXT("/Game/Generated/Materials/M_RgTireSteam.M_RgTireSteam"),
		TEXT("/Game/Generated/Materials/M_RgTireDust.M_RgTireDust"),
		TEXT("/Game/Generated/Materials/M_RgTireDebris.M_RgTireDebris"),
	};
	UMaterialInterface* Bases[KindCount] = {};
	bool bFound = Mesh != nullptr;
	for (int32 K = 0; K < KindCount; ++K)
	{
		Bases[K] = LoadObject<UMaterialInterface>(nullptr, Names[K]);
		bFound = bFound && Bases[K] != nullptr;
	}
	if (!bFound)
	{
		UE_LOG(LogRacingRender, Error, TEXT("RG_TIRE SM_RgQuad ou matériau d'émission absent : tools/unreal/build-materials.ps1"));
		SetActorTickEnabled(false);
		return;
	}
	for (int32 K = 0; K < KindCount; ++K) Bases[K]->EnsureIsComplete();
	if (GShaderCompilingManager) GShaderCompilingManager->FinishAllCompilation();   // sinon matériau par défaut tant que les shaders compilent
	for (int32 K = 0; K < KindCount; ++K)
	{
		Materials.Add(UMaterialInstanceDynamic::Create(Bases[K], this));
		Parts[K]->SetStaticMesh(Mesh);
		Parts[K]->SetMaterial(0, Materials.Last());
	}
	UE_LOG(LogRacingRender, Log, TEXT("RG_TIRE pret emissions=%d"), KindCount);
}

void ARacingTireEmissions::ResetState()
{
	Capacity = 0;   // bassins refaits (particules effacées)
}

void ARacingTireEmissions::PushCabinBox(const ARacingCarPawn& Pawn, bool bInterior)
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

void ARacingTireEmissions::Emit(EKind Kind, const FVector& OriginM, const FVector& VelocityMps, float LifeS, float Now)
{
	FRacingParticle P;
	P.Origin = FVector3f(OriginM * 100.0);
	P.Velocity = FVector3f(VelocityMps * 100.0);
	P.BirthTime = Now;
	P.Life = LifeS * (1.f - LifeRandomness * Random.FRand());
	Pools[Kind].Emit(P);
}

void ARacingTireEmissions::EmitWheel(const rg_emission_spawn_view& Spawns, const rg_tire_emission_view& E, const FVector& ContactCm, const FVector& Forward, float Now)
{
	// Nombres de particules publiés par l'hôte (view.effects.spawns) ; herbe, nappes et mottes n'ont pas de bassin ici.
	const int32 Smoke = Spawns.smoke, Steam = Spawns.steam, Dust = Spawns.dust, Debris = Spawns.debris;
	if (Smoke + Steam + Dust + Debris == 0) return;

	FVector Ejection = ToVector(E.ejection_velocity);
	if (Ejection.ContainsNaN()) Ejection = FVector::UpVector;
	const FVector Horizontal(Ejection.X, Ejection.Y, 0.0);
	const double Slip = Horizontal.Size();
	const FVector Dir = Slip > 0.3 ? Horizontal / Slip : (-Forward).GetSafeNormal2D();
	const FVector Side = FVector::CrossProduct(FVector::UpVector, Dir).GetSafeNormal();
	const double Speed = FMath::Max(Slip, static_cast<double>(SpeedFloorMps));
	const FVector Contact = ContactCm / 100.0;   // m

	auto Range = [this](float Min, float Max) { return Random.FRandRange(Min, Max); };
	// Dispersion de SpawnPuffs (Godot) : composante verticale réduite de 40 %.
	auto Jitter = [&]() { return FVector(Range(-1.f, 1.f), Range(-1.f, 1.f) * 0.6f, Range(-1.f, 1.f)); };
	auto Puffs = [&](EKind Kind, int32 Count, const FVector& Velocity, float Spread, float Life)
	{
		for (int32 I = 0; I < Count; ++I)
		{
			const FVector Jit = Jitter();
			Emit(Kind, Contact + Jit * 0.04, Velocity + Jit * Spread * (1.0 + Velocity.Size() * 0.2), Life, Now);
		}
	};
	Puffs(SmokeKind, Smoke, Ejection, PuffSpread, SmokeLife);
	Puffs(SteamKind, Steam, Ejection * 0.5 + FVector::UpVector * 0.6, SteamSpread, SteamLife);

	// Débris : grains lancés dans la direction de glissement, à élévation aléatoire (Throw de Godot).
	for (int32 I = 0; I < Debris; ++I)
	{
		const FVector Origin = Contact + Dir * Range(0.05f, 0.3f) + Side * Range(-TreadHalfWidthM, TreadHalfWidthM)
			+ FVector::UpVector * (Range(0.f, 1.f) * Range(0.f, 1.f) * 0.35f);
		const float Elevation = FMath::DegreesToRadians(Range(4.f, 42.f));
		const float Scale = static_cast<float>(Speed) * Range(0.35f, 1.1f);
		const FVector Heading = Dir.RotateAngleAxis(FMath::RadiansToDegrees(Range(-0.3f, 0.3f)), FVector::UpVector);
		const FVector Thrown = Heading * FMath::Cos(Elevation) * Scale + FVector::UpVector * FMath::Sin(Elevation) * Scale;
		// Gauss() de Godot par composante (Box-Muller), y réduit de moitié.
		auto Gauss = [&]()
		{
			const float U = FMath::Max(1e-6f, Random.FRand()), V = Random.FRand();
			return FMath::Sqrt(-2.f * FMath::Loge(U)) * FMath::Cos(2.f * PI * V);
		};
		const FVector Noise(Gauss(), Gauss() * 0.5f, Gauss());
		Emit(DebrisKind, Origin, Thrown + Noise * 0.35, DebrisLife, Now);
	}

	// Poussière : nuage ocre devant la roue, qui retombe.
	for (int32 I = 0; I < Dust; ++I)
	{
		const FVector Origin = Contact + Dir * 0.3 + Side * Range(-0.2f, 0.2f) + FVector::UpVector * 0.15;
		const FVector Velocity = Dir * Speed * Range(0.1f, 0.35f) + FVector::UpVector * Range(0.3f, 1.f) + Side * Range(-0.5f, 0.5f);
		Emit(DustKind, Origin, Velocity, DustLife, Now);
	}
}

void ARacingTireEmissions::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	const URacingHostSubsystem* Host = GetGameInstance() ? GetGameInstance()->GetSubsystem<URacingHostSubsystem>() : nullptr;
	const rg_frame_view* View = Host ? Host->GetLastView() : nullptr;
	const APlayerCameraManager* Manager = UGameplayStatics::GetPlayerCameraManager(this, 0);
	const ARacingCarPawn* Pawn = Cast<ARacingCarPawn>(UGameplayStatics::GetPlayerPawn(this, 0));
	if (!View || !Manager || !Pawn || !Pawn->IsBuilt()) return;
	const FVector Camera = Manager->GetCameraLocation();
	// Image revenue en arrière (nouveau départ) : compteurs et masse en attente repartent de zéro.
	if (View->tick < LastTick) ResetState();
	LastTick = View->tick;

	const int32 MaxEmissions = RacingRender::MaxTireEmissions();
	if (MaxEmissions != Capacity)
	{
		Capacity = MaxEmissions;
		const int32 SmokeCount = MaxEmissions * SmokeShare / 100, SteamCount = MaxEmissions * SteamShare / 100;
		const int32 DustCount = MaxEmissions * DustShare / 100;
		Pools[SmokeKind].Init(Parts[SmokeKind], SmokeCount);
		Pools[SteamKind].Init(Parts[SteamKind], SteamCount);
		Pools[DustKind].Init(Parts[DustKind], DustCount);
		Pools[DebrisKind].Init(Parts[DebrisKind], MaxEmissions - SmokeCount - SteamCount - DustCount);
	}
	// Les bornes sont fixes autour du composant (200 m) : il suit la caméra.
	if (FVector::DistSquared(Camera, GetActorLocation()) > FMath::Square(5000.0)) SetActorLocation(Camera);

	PushCabinBox(*Pawn, View->camera.view_index == 2 && View->camera.free_active == 0);

	const bool bPublished = (View->tyres.presence & (1 << 7)) != 0;   // hôte : émissions publiées
	const float Now = GetWorld()->GetTimeSeconds();
	if (bPublished)
	{
		const FTransform Body = Pawn->GetActorTransform();
		const FVector Forward = Body.GetUnitAxis(EAxis::X), Up = Body.GetUnitAxis(EAxis::Z);
		const float RadiusCm = Pawn->GetWheelRadiusCm();
		for (int32 W = 0; W < 4; ++W)
		{
			const rg_tire_emission_view& E = View->tyres.emissions.items[W];
			const FVector ContactCm = Pawn->GetWheelCenter(W) - Up * RadiusCm;
			EmitWheel(View->effects.spawns.items[W], E, ContactCm, Forward, Now);
			if (!bReported && (View->effects.spawns.items[W].smoke > 0 || View->effects.spawns.items[W].dust > 0))
			{
				bReported = true;
				UE_LOG(LogRacingRender, Log, TEXT("RG_TIRE premiere emission roue=%d fumee=%d poussiere=%d"), W,
					View->effects.spawns.items[W].smoke, View->effects.spawns.items[W].dust);
			}
		}
	}
	for (FRacingParticlePool& Pool : Pools) Pool.Flush();
}
