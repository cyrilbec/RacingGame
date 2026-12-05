#include "RacingCarSoftParts.h"
#include "RacingHostSettings.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "Materials/Material.h"
#include "Materials/MaterialInstanceDynamic.h"

namespace
{
	constexpr float Gravity = 9.80665f;
	constexpr float MaxSubstepSeconds = 1.f / 240.f;
	constexpr float MaxAcceleration = 50.f;

	bool IsFiniteVector(const FVector3f& V) { return FMath::IsFinite(V.X) && FMath::IsFinite(V.Y) && FMath::IsFinite(V.Z); }

	/** Écart à la force au repos, borné par axe. */
	FVector3f Dynamic(const FVector3f& Force)
	{
		return FVector3f(FMath::Clamp(Force.X, -MaxAcceleration, MaxAcceleration),
			FMath::Clamp(Force.Y - Gravity, -MaxAcceleration, MaxAcceleration), FMath::Clamp(Force.Z, -MaxAcceleration, MaxAcceleration));
	}

	/** Un pas d'oscillateur par axe, arrêté en butée (vitesse perdue). */
	void Oscillate(FVector3f& Offset, FVector3f& Velocity, const FVector3f& Drive, const FVector3f& Omega, float Damping, float Limit, float Dt)
	{
		for (int32 Axis = 0; Axis < 3; ++Axis)
		{
			const float W = Omega[Axis];
			Velocity[Axis] += (Drive[Axis] - W * W * Offset[Axis] - 2.f * Damping * W * Velocity[Axis]) * Dt;
			Offset[Axis] += Velocity[Axis] * Dt;
			const float Clamped = FMath::Clamp(Offset[Axis], -Limit, Limit);
			if (Clamped != Offset[Axis])
			{
				Velocity[Axis] = 0.f;
				Offset[Axis] = Clamped;
			}
		}
	}
}

void FRacingDriverBody::Reset()
{
	Head = Velocity = FVector3f::ZeroVector;
}

void FRacingDriverBody::Step(float DeltaSeconds, const FVector3f& SpecificForce)
{
	if (!(DeltaSeconds > 0.f) || !FMath::IsFinite(DeltaSeconds)) return;
	if (!IsFiniteVector(SpecificForce)) { Reset(); return; }
	const FVector3f Drive = -Dynamic(SpecificForce) * 0.6f;   // la tête retarde sur la voiture
	// Fréquences : latérale 2 Hz, verticale 3,5 Hz, longitudinale 2,5 Hz.
	const FVector3f Omega(UE_TWO_PI * 2.f, UE_TWO_PI * 3.5f, UE_TWO_PI * 2.5f);
	const int32 Steps = FMath::Max(1, FMath::CeilToInt(DeltaSeconds / MaxSubstepSeconds));
	for (int32 i = 0; i < Steps; ++i) Oscillate(Head, Velocity, Drive, Omega, 0.45f, 0.12f, DeltaSeconds / Steps);
}

void FRacingWindowNet::Reset()
{
	Center = Velocity = PreviousDynamic = FVector3f::ZeroVector;
	RippleM = RippleVelocity = 0.f;
	bHasPrevious = false;
}

void FRacingWindowNet::Step(float DeltaSeconds, const FVector3f& SpecificForce)
{
	if (!(DeltaSeconds > 0.f) || !FMath::IsFinite(DeltaSeconds)) return;
	if (!IsFiniteVector(SpecificForce)) { Reset(); return; }
	const FVector3f Force = Dynamic(SpecificForce);
	const FVector3f Drive = -Force * 0.3f;
	const FVector3f Omega(UE_TWO_PI * 4.f, UE_TWO_PI * 6.f, UE_TWO_PI * 5.f);
	// L'ondulation est excitée par la variation de la force (bosses, vibreurs), pas par son niveau.
	const FVector3f Jerk = bHasPrevious ? (Force - PreviousDynamic) / DeltaSeconds : FVector3f::ZeroVector;
	PreviousDynamic = Force;
	bHasPrevious = true;
	const float Excitation = FMath::Clamp(Jerk.Y * 0.6f + Jerk.X * 0.3f, -600.f, 600.f) * 0.00004f;
	const float RippleOmega = UE_TWO_PI * 12.f;
	const int32 Steps = FMath::Max(1, FMath::CeilToInt(DeltaSeconds / MaxSubstepSeconds));
	const float Dt = DeltaSeconds / Steps;
	for (int32 i = 0; i < Steps; ++i)
	{
		Oscillate(Center, Velocity, Drive, Omega, 0.25f, 0.02f, Dt);
		RippleVelocity += (RippleOmega * RippleOmega * Excitation - RippleOmega * RippleOmega * RippleM
			- 2.f * 0.10f * RippleOmega * RippleVelocity) * Dt;
		RippleM = FMath::Clamp(RippleM + RippleVelocity * Dt, -0.006f, 0.006f);
	}
}

void FRacingCarSoftParts::Create(UObject* Outer, USceneComponent* Root, bool bNet, double Factor,
	TArray<TObjectPtr<UMaterialInstanceDynamic>>& Body, TArray<TObjectPtr<UMaterialInstanceDynamic>>& Cabin)
{
	if (!Root || !(Factor > 0.0)) return;
	ModelCmPerMeter = 100.0 / Factor;
	const TCHAR* What = bNet ? TEXT("filet") : TEXT("harnais");
	UMaterialInterface* Soft = LoadObject<UMaterialInterface>(nullptr, TEXT("/Game/Generated/Materials/Car/M_RgCarTrimSoft.M_RgCarTrimSoft"));
	if (!Soft)
	{
		UE_LOG(LogRacingHost, Warning, TEXT("RG_CAR %s : M_RgCarTrimSoft absent (tools/unreal/build-materials.ps1)"), What);
		return;
	}
	TArray<USceneComponent*> Found;
	Root->GetChildrenComponents(true, Found);
	Found.Insert(Root, 0);
	TArray<TWeakObjectPtr<UMaterialInstanceDynamic>>& Pieces = bNet ? Net : Harness;
	int32 Rigid = 0;
	for (USceneComponent* Component : Found)
	{
		UStaticMeshComponent* Mesh = Cast<UStaticMeshComponent>(Component);
		if (!Mesh || !Mesh->GetStaticMesh()) continue;
		// Boîte du maillage (repère local, cm) : x, y glTF = x, z ici (y haut glTF = z ici, z glTF = y ici).
		const FBox Box = Mesh->GetStaticMesh()->GetBoundingBox();
		const FVector Size = Box.GetSize();
		for (int32 Slot = 0; Slot < Mesh->GetNumMaterials(); ++Slot)
		{
			UMaterialInterface* Source = Mesh->GetMaterial(Slot);
			const UMaterial* Master = Source ? Source->GetMaterial() : nullptr;
			if (!Master || Master->GetName() != TEXT("M_RgCarTrim"))
			{
				++Rigid;
				UE_LOG(LogRacingHost, Warning, TEXT("RG_CAR %s : %s emplacement %d hors M_RgCarTrim (%s), laisse rigide"), What,
					*Mesh->GetName(), Slot, Master ? *Master->GetName() : TEXT("aucun"));
				continue;
			}
			UMaterialInstanceDynamic* Instance = UMaterialInstanceDynamic::Create(Soft, Outer);
			Instance->CopyMaterialUniformParameters(Source);
			UMaterialInstanceDynamic* Replaced = Cast<UMaterialInstanceDynamic>(Source);
			if (Replaced && Cabin.Contains(Replaced)) Cabin.Add(Instance);
			else if (Replaced && Body.Contains(Replaced)) Body.Add(Instance);
			Instance->SetScalarParameterValue(TEXT("SoftNet"), bNet ? 1.f : 0.f);
			// Harnais : suivi nul sous 30 % de la hauteur, entier à 95 %.
			Instance->SetScalarParameterValue(TEXT("SoftHeightMin"), static_cast<float>(Box.Min.Z));
			Instance->SetScalarParameterValue(TEXT("SoftHeightRange"), static_cast<float>(FMath::Max(Size.Z, 1.0)));
			// Filet : u le long (z glTF), v en travers (y glTF).
			Instance->SetVectorParameterValue(TEXT("SoftBox"), FLinearColor(static_cast<float>(Box.Min.Y), static_cast<float>(Box.Min.Z),
				static_cast<float>(FMath::Max(Size.Y, 1.0)), static_cast<float>(FMath::Max(Size.Z, 1.0))));
			Mesh->SetMaterial(Slot, Instance);
			Pieces.Add(Instance);
		}
		Mesh->SetBoundsScale(1.2f);   // marge d'élimination (ExtraCullMargin de Godot)
	}
	UE_LOG(LogRacingHost, Log, TEXT("RG_CAR %s : %d emplacement(s) deformable(s), %d rigide(s)"), What, Pieces.Num(), Rigid);
}

void FRacingCarSoftParts::Present(const rg_frame_view& View, float Dt, const FTransform& Model)
{
	if (View.dynamics.motion.is_valid)
	{
		const float Step = FMath::Clamp(Dt, 0.f, 0.1f);
		const FVector3f Force = ForceInModel(View.dynamics.motion.specific_force);
		Driver.Step(Step, Force);
		NetMotion.Step(Step, Force);
	}
	Push(Model);
}

void FRacingCarSoftParts::Reset(const FTransform& Model)
{
	Driver.Reset();
	NetMotion.Reset();
	Push(Model);
}

void FRacingCarSoftParts::Push(const FTransform& Model)
{
	// Mètres dans les axes du modèle Godot -> repère du modèle importé (cm) -> monde.
	auto ToWorld = [&](const FVector3f& G) { return Model.TransformVector(FVector(-G.Z, G.X, G.Y) * ModelCmPerMeter); };
	HarnessWorld = ToWorld(Driver.TorsoOffset());
	NetWorld = ToWorld(NetMotion.CenterOffset());
	const FVector Ripple = ToWorld(FVector3f(NetMotion.Ripple(), 0.f, 0.f));   // en travers du filet (X du modèle)
	for (const TWeakObjectPtr<UMaterialInstanceDynamic>& Piece : Harness)
		if (Piece.IsValid()) Piece->SetVectorParameterValue(TEXT("SoftOffset"), FLinearColor(HarnessWorld));
	for (const TWeakObjectPtr<UMaterialInstanceDynamic>& Piece : Net)
		if (Piece.IsValid())
		{
			Piece->SetVectorParameterValue(TEXT("SoftOffset"), FLinearColor(NetWorld));
			Piece->SetVectorParameterValue(TEXT("SoftRipple"), FLinearColor(Ripple));
		}
}
