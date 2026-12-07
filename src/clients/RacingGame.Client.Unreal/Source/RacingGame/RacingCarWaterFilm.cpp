#include "RacingGameStrict.h"
#include "RacingCarWaterFilm.h"
#include "RacingHostSettings.h"
#include "Engine/TextureRenderTarget2D.h"
#include "Kismet/KismetRenderingLibrary.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "Misc/App.h"

namespace
{
	constexpr int32 FilmSize = 256;
	// Les gains publiés (rain_gain, flow_gain, merge_gain) sont fixés dans M_RgCarWaterFilmStep (tools/unreal/rg_car_materials.py).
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

void FRacingCarWaterFilm::Step(UObject* WorldContext, const rg_water_film_view& Film)
{
	if (!Passes[Write]) return;
	if (Film.clear_film > 0.5f) Reset(WorldContext);
	UMaterialInstanceDynamic* Pass = Passes[Write];
	Pass->SetScalarParameterValue(TEXT("Rain"), Film.wet);
	Pass->SetVectorParameterValue(TEXT("Accel"), FLinearColor(Film.accel_x_mps2, Film.accel_y_mps2, 0.f));
	Pass->SetScalarParameterValue(TEXT("Dt"), Film.dt);
	UKismetRenderingLibrary::DrawMaterialToRenderTarget(WorldContext, Targets[Write], Pass);
	Write = 1 - Write;
}

void FRacingCarWaterFilm::Reset(UObject* WorldContext)
{
	for (UTextureRenderTarget2D* Target : Targets)
		if (Target) UKismetRenderingLibrary::ClearRenderTarget2D(WorldContext, Target, FLinearColor::Black);
}

UTexture* FRacingCarWaterFilm::Texture() const
{
	return Passes[Write] ? Targets[1 - Write].Get() : nullptr;
}
