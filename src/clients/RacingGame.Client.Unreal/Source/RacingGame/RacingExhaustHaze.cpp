#include "RacingGameStrict.h"
#include "RacingExhaustHaze.h"
#include "RacingRender.h"
#include "RacingRenderQuality.h"
#include "RacingRenderSettings.h"
#include "Engine/StaticMesh.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "Math/RotationMatrix.h"

URacingExhaustHaze::URacingExhaustHaze()
{
	SetCollisionEnabled(ECollisionEnabled::NoCollision);
	SetCastShadow(false);
	SetVisibility(false);
}

float URacingExhaustHaze::Compute(float Throttle01, float Rpm, float SpeedMps)
{
	if (!(Rpm > 0.f) || !(SpeedMps > 0.f)) return 0.f;
	const float T = FMath::IsFinite(Throttle01) ? Throttle01 : 0.f;
	return FMath::Clamp(0.25f + 0.75f * T, 0.f, 1.f);
}

int32 URacingExhaustHaze::EffectiveSetting()
{
	const int32 Value = RacingRender::Setting(RG_HOST_RENDER_SETTING_EXHAUST_HAZE);
	if (Value >= 0) return Value;
	static const int32 ByQuality[] = { 0, 0, 1, 1 };
	return ByQuality[FMath::Clamp(RacingRender::CurrentQuality(), 0, 3)];
}

URacingExhaustHaze* URacingExhaustHaze::Create(AActor* Owner, USceneComponent* Parent, const FVector& LocalCm, int32 Setting)
{
	if (Setting <= 0 || !Owner || !Parent) return nullptr;
	UStaticMesh* Plane = LoadObject<UStaticMesh>(nullptr, TEXT("/Engine/BasicShapes/Plane.Plane"));
	UMaterialInterface* Master = LoadObject<UMaterialInterface>(nullptr, TEXT("/Game/Generated/Materials/M_RgExhaustHaze.M_RgExhaustHaze"));
	if (!Plane || !Master) return nullptr;
	URacingExhaustHaze* Haze = NewObject<URacingExhaustHaze>(Owner, TEXT("ExhaustHaze"));
	Haze->SetStaticMesh(Plane);
	Haze->Material = UMaterialInstanceDynamic::Create(Master, Haze);
	Haze->SetMaterial(0, Haze->Material);
	// Plan de base 100 cm dans XY : X = hauteur (60 cm), Y = largeur (35 cm).
	Haze->SetRelativeScale3D(FVector(0.6, 0.35, 1.0));
	Haze->SetupAttachment(Parent);
	Haze->RegisterComponent();
	Haze->SetRelativeLocation(LocalCm);
	return Haze;
}

void URacingExhaustHaze::Present(float Throttle01, float Rpm, float SpeedMps, const FVector& CameraLocation)
{
	Strength = Compute(Throttle01, Rpm, SpeedMps);
	SetVisibility(Strength > 0.f);
	if (Material) Material->SetScalarParameterValue(TEXT("Strength"), Strength);
	if (Strength <= 0.f) return;
	FVector ToCamera = CameraLocation - GetComponentLocation();
	ToCamera.Z = 0.0;
	if (!ToCamera.Normalize()) return;
	// Normale du plan (Z local) vers la caméra, hauteur (X local) à la verticale : billboard d'axe vertical.
	SetWorldRotation(FRotationMatrix::MakeFromZX(ToCamera, FVector::UpVector).ToQuat());
}
