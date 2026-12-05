#include "RacingCarWaterFilm.h"
#include "RacingHostSettings.h"
#include "Engine/TextureRenderTarget2D.h"
#include "Kismet/KismetRenderingLibrary.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "Misc/App.h"

namespace
{
	constexpr int32 FilmSize = 256;
	// Les gains (pluie 0,25, écoulement 0,6, fusion 0,15) sont dans M_RgCarWaterFilmStep (tools/unreal/rg_car_materials.py).
	constexpr float MaxDt = 1.f / 30.f;
	constexpr float AccelTimeConstantSeconds = 0.08f;
}

bool FRacingCarWaterFilm::Create(UObject* Owner)
{
	if (!FApp::CanEverRender()) return false;
	UMaterialInterface* Master = LoadObject<UMaterialInterface>(nullptr, TEXT("/Game/Generated/Materials/Car/M_RgCarWaterFilmStep.M_RgCarWaterFilmStep"));
	if (!Master)
	{
		UE_LOG(LogRacingHost, Warning, TEXT("RG_CAR film : M_RgCarWaterFilmStep absent (lancer tools/unreal/build-materials.ps1)"));
		return false;
	}
	for (int32 i = 0; i < 2; ++i)
	{
		UTextureRenderTarget2D* Target = NewObject<UTextureRenderTarget2D>(Owner);
		Target->RenderTargetFormat = RTF_R16f;
		Target->ClearColor = FLinearColor::Black;
		Target->AddressX = TA_Clamp;
		Target->AddressY = TA_Clamp;
		Target->bAutoGenerateMips = false;
		Target->InitAutoFormat(FilmSize, FilmSize);
		Target->UpdateResourceImmediate(true);
		Targets[i] = Target;
	}
	for (int32 i = 0; i < 2; ++i)
	{
		Passes[i] = UMaterialInstanceDynamic::Create(Master, Owner);
		Passes[i]->SetTextureParameterValue(TEXT("PrevFilm"), Targets[1 - i]);
	}
	UE_LOG(LogRacingHost, Log, TEXT("RG_CAR film cibles=2 taille=%d"), FilmSize);
	return true;
}

void FRacingCarWaterFilm::Step(UObject* WorldContext, const rg_frame_view& View, float Dt)
{
	if (!Passes[Write]) return;
	if (!FMath::IsFinite(Dt) || Dt < 0.f) Dt = 0.f;
	// Accélération comme VehicleSurfaceState.AccelFromSpeed : (vitesse - précédente) / dt, passe-bas de 0,08 s ; latérale nulle.
	const float Speed = FMath::IsFinite(View.dynamics.speed_mps) ? View.dynamics.speed_mps : 0.f;
	if (Dt > 0.f)
	{
		const float Raw = FMath::IsFinite(PrevSpeedMps) ? (Speed - PrevSpeedMps) / Dt : 0.f;
		LongAccelMps2 += (Raw - LongAccelMps2) * (1.f - FMath::Exp(-Dt / AccelTimeConstantSeconds));
	}
	PrevSpeedMps = Speed;

	const float Rain = FMath::IsFinite(View.weather.rain01) ? FMath::Clamp(View.weather.rain01, 0.f, 1.f) : 0.f;
	UMaterialInstanceDynamic* Pass = Passes[Write];
	Pass->SetScalarParameterValue(TEXT("Rain"), Rain);
	Pass->SetVectorParameterValue(TEXT("Accel"), FLinearColor(0.f, LongAccelMps2, 0.f));
	Pass->SetScalarParameterValue(TEXT("Dt"), FMath::Min(Dt, MaxDt));
	UKismetRenderingLibrary::DrawMaterialToRenderTarget(WorldContext, Targets[Write], Pass);
	Write = 1 - Write;
}

void FRacingCarWaterFilm::Reset(UObject* WorldContext)
{
	PrevSpeedMps = NAN;
	LongAccelMps2 = 0.f;
	for (UTextureRenderTarget2D* Target : Targets)
		if (Target) UKismetRenderingLibrary::ClearRenderTarget2D(WorldContext, Target, FLinearColor::Black);
}

UTexture* FRacingCarWaterFilm::Texture() const
{
	return Passes[Write] ? Targets[1 - Write].Get() : nullptr;
}
