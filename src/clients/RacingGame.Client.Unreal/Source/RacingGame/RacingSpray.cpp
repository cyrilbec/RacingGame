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
	// SprayView.cs : masses par particule, portée d'émission, plafond par image, brume.
	constexpr double EmissionRangeCm = 8000.0;
	constexpr float MistFadeStartM = 100.f, MistFadeEndM = 150.f;
	// Émetteurs : durée de vie (s, réduite au hasard de 30 % au plus), échelle du quad de 1 m, opacité au plateau.
	constexpr float BowLife = 0.6f, JetLife = 0.5f, LifeRandomness = 0.3f;
	constexpr float BowSizeMinCm = 35.f, BowSizeMaxCm = 70.f, BowOpacity = 0.45f;
	constexpr float JetSizeMinCm = 20.f, JetSizeMaxCm = 45.f, JetOpacity = 0.35f;
	constexpr int32 BowShare = 3, JetShare = 4;   // 3 000 et 4 000 particules côté Godot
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
	bNative = Host && Host->CopyParticleLooks(Looks) > 0 && Feed.Init(*this, Looks);
	Received.Reserve(RG_PARTICLE_SPAWN_CAPACITY);
	Sprays.Reserve(RG_PARTICLE_SPAWN_CAPACITY);
	UE_LOG(LogRacingRender, Log, TEXT("RG_SPRAY pret gerbes=%d brume=%d niagara=%d"), Spray->IsComplete() ? 1 : 0, MistBase->IsComplete() ? 1 : 0, bNative ? 1 : 0);
}

void ARacingSpray::ResetState()
{
	SprayCapacity = 0;   // bassins refaits (particules effacées)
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

bool ARacingSpray::CarFrame(int32 Car, const rg_frame_view& View, const ARacingCarPawn& Pawn, FCarFrame& Out) const
{
	if (Car == 0)
	{
		const FTransform Body = Pawn.GetActorTransform();
		Out.Forward = Body.GetUnitAxis(EAxis::X);
		Out.Right = Body.GetUnitAxis(EAxis::Y);
		Out.Up = Body.GetUnitAxis(EAxis::Z);
		Out.RadiusCm = Pawn.GetWheelRadiusCm();
		for (int32 W = 0; W < 4; ++W) Out.Contact[W] = Pawn.GetWheelCenter(W) - Out.Up * Out.RadiusCm;
		return true;
	}
	const URacingHostSubsystem* Host = GetGameInstance() ? GetGameInstance()->GetSubsystem<URacingHostSubsystem>() : nullptr;
	const rg_session_info* Session = Host ? Host->GetSessionInfo() : nullptr;
	const int32 Index = Car - 1;
	if (!Session || !Session->opponents || Index >= Session->opponent_count || Index >= View.opponent_count) return false;
	const rg_vehicle_info& Vehicle = Session->opponents[Index];
	const rg_opponent_view& Opponent = View.opponents.items[Index];
	const rg_quat& R = Opponent.body.rotation;
	FQuat Rotation(R.x, R.y, R.z, R.w);
	if (Rotation.SizeSquared() < 1e-12) Rotation = FQuat::Identity;
	Rotation.Normalize();
	Out.Forward = Rotation.GetAxisX();
	Out.Right = Rotation.GetAxisY();
	Out.Up = Rotation.GetAxisZ();
	Out.RadiusCm = Vehicle.wheel_radius_m * 100.f;
	const FVector Position = ToVector(Opponent.body.position);
	for (int32 W = 0; W < 4; ++W)
	{
		// Hauteur du centre de masse non publiée par adversaire : celle de la voiture du joueur.
		const float Suspension = Opponent.wheels.items[W].suspension_meters;
		const float Along = (W < 2 ? Vehicle.front_axle_offset_m : Vehicle.rear_axle_offset_m) * 100.f;
		const float Side = ((W & 1) == 0 ? -0.5f : 0.5f) * (W < 2 ? Vehicle.front_track_m : Vehicle.rear_track_m) * 100.f;
		const float Height = -Pawn.GetCenterOfMassHeightCm() + (FMath::IsFinite(Suspension) ? FMath::Max(0.f, Suspension) * 100.f : 0.f);
		Out.Contact[W] = Position + Out.Forward * Along + Out.Right * Side + Out.Up * Height;
	}
	return true;
}

void ARacingSpray::Emit(FRacingParticlePool& Pool, const FVector& OriginCm, const FVector& VelocityMps, const FVector& ObserverMps, float LifeS, float Now)
{
	// SprayView.Emit : module à ±15 %, cône de ±7,5 % du module par axe.
	const double Scale = 1.0 + 0.15 * Random.FRandRange(-1.f, 1.f);
	const FVector Jitter(Random.FRandRange(-0.5f, 0.5f), Random.FRandRange(-0.5f, 0.5f), Random.FRandRange(-0.5f, 0.5f));
	const FVector Velocity = VelocityMps * Scale + Jitter * (0.15 * VelocityMps.Size()) - ObserverMps;
	FRacingParticle P;
	P.Origin = FVector3f(OriginCm);
	P.Velocity = FVector3f(Velocity * 100.0);
	P.BirthTime = Now;
	P.Life = LifeS * (1.f - LifeRandomness * Random.FRand());
	Pool.Emit(P);
}

void ARacingSpray::EmitCar(int32 Car, const FCarFrame& Frame, const rg_frame_view& View, float Now)
{
	const double Speed = Frame.VelocityMps.Size();
	for (int32 W = 0; W < 4; ++W)
	{
		const int32 Slot = Car * 4 + W;
		// Nombres de gerbes de l'image publiés par l'hôte (view.effects.spray_*_spawns).
		const int32 Bows = View.effects.spray_bow_spawns.items[Slot], Jets = View.effects.spray_jet_spawns.items[Slot];
		if (Bows + Jets == 0) continue;
		const FVector Side = (W & 1) == 0 ? -Frame.Right : Frame.Right;   // la roue gauche projette à gauche
		const FVector BowOrigin = Frame.Contact[W] + Frame.Forward * (0.9 * Frame.RadiusCm) + Side * 15.0;
		const FVector BowVelocity = Frame.VelocityMps * 0.3 + Side * (2.0 + 0.15 * Speed) + Frame.Up * (1.0 + 0.05 * Speed);
		for (int32 I = 0; I < Bows; ++I) Emit(BowPool, BowOrigin, BowVelocity, Frame.ObserverMps, BowLife, Now);
		const FVector JetOrigin = Frame.Contact[W] - Frame.Forward * (0.4 * Frame.RadiusCm) + Frame.Up * (0.6 * Frame.RadiusCm);
		const FVector JetVelocity = Frame.VelocityMps * 0.85 + Frame.Up * (0.08 * Speed);
		for (int32 I = 0; I < Jets; ++I) Emit(JetPool, JetOrigin, JetVelocity, Frame.ObserverMps, JetLife, Now);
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

	const int32 MaxSpray = RacingRender::MaxSprayParticles(), MaxPuffs = RacingRender::MaxMistPuffs();
	if (!bNative && MaxSpray != SprayCapacity)
	{
		SprayCapacity = MaxSpray;
		BowPool.Init(Bow, MaxSpray * BowShare / (BowShare + JetShare));
		JetPool.Init(Jet, MaxSpray - MaxSpray * BowShare / (BowShare + JetShare));
	}
	if (MaxPuffs != MistCapacity)
	{
		MistCapacity = MaxPuffs;
		MistShown = 0;
		Mist->ClearInstances();
		Mist->SetNumCustomDataFloats(MistFloats);
		TArray<FTransform> Transforms;
		Transforms.Init(FTransform::Identity, MistCapacity);
		Mist->AddInstances(Transforms, false, false);
		bMistDirty = true;
	}
	// Les bornes sont fixes autour du composant (200 m) : il suit la caméra.
	if (FVector::DistSquared(Camera, GetActorLocation()) > FMath::Square(5000.0)) SetActorLocation(Camera);

	PushCabinBox(*Pawn, View->camera.view_index == 2 && View->camera.free_active == 0);

	if (bNative)
	{
		// Gerbes : particules de l'hôte, positions et vitesses déjà calculées (toutes voitures).
		Host->CopyParticleSpawns(Received);
		Sprays.Reset();
		for (const rg_particle_spawn& S : Received)
			if (S.kind == 8 || S.kind == 9) Sprays.Add(S);   // SprayBow, SprayJet
		Feed.Push(Sprays);
		PresentMist(*View, Camera);
		if (bMistDirty)
		{
			bMistDirty = false;
			Mist->MarkRenderStateDirty();
		}
		return;
	}

	const float Now = GetWorld()->GetTimeSeconds();
	const int32 Cars = FMath::Min(1 + static_cast<int32>(View->opponent_count), 32);
	for (int32 Car = 0; Car < 32; ++Car)
	{
		FCarFrame Frame;
		bool bEmit = Car < Cars && CarFrame(Car, *View, *Pawn, Frame)
			&& FVector::DistSquared((Frame.Contact[0] + Frame.Contact[3]) * 0.5, Camera) <= FMath::Square(EmissionRangeCm);
		if (!bEmit) continue;
		const rg_spray_car_view& Flow = View->spray_cars.items[Car];
		Frame.VelocityMps = ToVector(Flow.velocity);
		if (Frame.VelocityMps.ContainsNaN()) Frame.VelocityMps = FVector::ZeroVector;
		const int32 Bows = View->effects.spray_bow_spawns.items[Car * 4 + 2];
		EmitCar(Car, Frame, *View, Now);
		if (!bReported && Bows > 0)
		{
			bReported = true;
			UE_LOG(LogRacingRender, Log, TEXT("RG_SPRAY premiere gerbe voiture=%d vitesse_mps=%.1f arcs=%d"), Car, Frame.VelocityMps.Size(), Bows);
		}
	}
	BowPool.Flush();
	JetPool.Flush();
	PresentMist(*View, Camera);
	if (bMistDirty)
	{
		bMistDirty = false;
		Mist->MarkRenderStateDirty();
	}
}
