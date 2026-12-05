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
	constexpr double RubberSmokeKg = 0.00015, SteamKg = 0.002, SoilDustKg = 0.002, GrassDustKg = SoilDustKg * 3.0;
	constexpr int32 MaxPerFrame = 48;   // EmissionParticleBudget.MaxPerFrame
	constexpr float SmokeLife = 1.8f, SteamLife = 1.0f, DustLife = 4.0f, DebrisLife = 1.8f, LifeRandomness = 0.3f;
	constexpr float PuffSpread = 0.35f, SteamSpread = 0.25f, SpeedFloorMps = 1.5f;
	constexpr float TreadHalfWidthM = 0.16f;   // TreadHalfWidth + 0,03 pour les grains
	// Surfaces : HostSurfaceKind (FrameView.Tyres.cs).
	constexpr int32 SurfaceGrass = 2, SurfaceGravel = 3, SurfaceSand = 4, SurfaceDirt = 5;
	// Part de chaque pool dans le nombre maximal du préréglage (contrat muet) : fumée 50 %, vapeur 10 %, poussière 25 %, débris le reste.
	constexpr int32 SmokeShare = 50, SteamShare = 10, DustShare = 25;

	/** Masse par grain de débris (VehicleTireEmissions.StyleOf, GrainKg) ; 0,004 kg hors sol meuble. */
	double DebrisKgOf(int32 Surface)
	{
		switch (Surface)
		{
		case SurfaceSand: return 0.0012;
		case SurfaceGravel: return 0.006;
		case SurfaceDirt: return 0.0015;
		case SurfaceGrass: return 0.008;
		default: return 0.004;
		}
	}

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

int32 ARacingTireEmissions::FBudget::Take(double CounterKg, double ParticleKg)
{
	if (!FMath::IsFinite(CounterKg)) return 0;
	if (!bHasReference || CounterKg < Reference)
	{
		Reference = CounterKg;
		Remainder = 0.0;
		bHasReference = true;
		return 0;
	}
	Remainder += CounterKg - Reference;
	Reference = CounterKg;
	if (!(ParticleKg > 0.0))
	{
		Remainder = 0.0;
		return 0;
	}
	const double Whole = FMath::Floor(Remainder / ParticleKg);
	Remainder -= Whole * ParticleKg;
	return static_cast<int32>(FMath::Min(Whole, static_cast<double>(MaxPerFrame)));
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
	for (auto& Wheel : Budgets)
		for (FBudget& Budget : Wheel) Budget = FBudget{};
	FMemory::Memzero(ForcedKg);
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

void ARacingTireEmissions::EmitWheel(int32 Wheel, const rg_tire_emission_view& E, const FVector& ContactCm, const FVector& Forward, float Now)
{
	const int32 Surface = E.surface;
	const double DustKg = Surface == SurfaceGrass ? GrassDustKg : SoilDustKg;
	// Chaque budget ne lit que la différence du compteur depuis l'image précédente (EmissionParticleBudget.Take).
	const int32 Smoke = Budgets[Wheel][SmokeKind].Take(E.rubber_smoke_kg, RubberSmokeKg);
	const int32 Steam = Budgets[Wheel][SteamKind].Take(E.steam_kg, SteamKg);
	const int32 Dust = Budgets[Wheel][DustKind].Take(E.soil_dust_kg, DustKg);
	const int32 Debris = Budgets[Wheel][DebrisKind].Take(E.soil_debris_kg, DebrisKgOf(Surface));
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

	const bool bForced = !FMath::IsNaN(ForcedSmokeKgPerS);
	const bool bPublished = (View->tyres.presence & (1 << 7)) != 0;   // hôte : émissions publiées
	const float Dt = FMath::IsFinite(DeltaSeconds) ? FMath::Clamp(DeltaSeconds, 0.f, 0.25f) : 0.f;
	const float Now = GetWorld()->GetTimeSeconds();
	if (bPublished || bForced)
	{
		const FTransform Body = Pawn->GetActorTransform();
		const FVector Forward = Body.GetUnitAxis(EAxis::X), Up = Body.GetUnitAxis(EAxis::Z);
		const float RadiusCm = Pawn->GetWheelRadiusCm();
		for (int32 W = 0; W < 4; ++W)
		{
			rg_tire_emission_view E = View->tyres.emissions.items[W];
			if (bForced)
			{
				// Pneu bloqué : compteur de fumée forcé, éjecté vers l'arrière à 6 m/s (sans éjection, la fumée reste au sol
				// dans le fondu de profondeur et disparaît).
				ForcedKg[W] += static_cast<double>(FMath::Max(0.f, ForcedSmokeKgPerS)) * Dt;
				E.rubber_smoke_kg = ForcedKg[W];
				E.steam_kg = E.soil_dust_kg = E.soil_debris_kg = 0.0;
				const FVector Ejected = -Forward * 6.0 + FVector::UpVector * 0.5;
				E.ejection_velocity = rg_vec3{ static_cast<float>(Ejected.X), static_cast<float>(Ejected.Y), static_cast<float>(Ejected.Z) };
			}
			const FVector ContactCm = Pawn->GetWheelCenter(W) - Up * RadiusCm;
			EmitWheel(W, E, ContactCm, Forward, Now);
			if (!bReported && (E.rubber_smoke_kg > 0.0 || E.soil_dust_kg > 0.0))
			{
				bReported = true;
				UE_LOG(LogRacingRender, Log, TEXT("RG_TIRE premiere emission roue=%d fumee_kg=%.5f poussiere_kg=%.5f force=%d"), W,
					E.rubber_smoke_kg, E.soil_dust_kg, bForced ? 1 : 0);
			}
		}
	}
	for (FRacingParticlePool& Pool : Pools) Pool.Flush();
}
