#include "RacingGameStrict.h"
#include "RacingRoadTextures.h"
#include "RacingHostSubsystem.h"
#include "RacingRender.h"
#include "Engine/Texture2D.h"
#include "RenderUtils.h"

namespace RacingRoad
{
	void RgbToBgra(const uint8* Rgb, int32 Pixels, uint8* Bgra)
	{
		for (int32 i = 0; i < Pixels; ++i)
		{
			Bgra[4 * i + 0] = Rgb[3 * i + 2];
			Bgra[4 * i + 1] = Rgb[3 * i + 1];
			Bgra[4 * i + 2] = Rgb[3 * i + 0];
			Bgra[4 * i + 3] = 255;
		}
	}
}

namespace
{
	constexpr float MinSendIntervalS = 0.25f;
	constexpr float MinLogIntervalS = 1.f;

	UTexture2D* CreateRoadTexture(int32 Width, int32 Height, EPixelFormat Format)
	{
		UTexture2D* Texture = UTexture2D::CreateTransient(Width, Height, Format);
		Texture->SRGB = false;
		Texture->Filter = TF_Nearest;
		Texture->AddressX = TA_Clamp;
		Texture->AddressY = TA_Clamp;
		Texture->NeverStream = true;
		Texture->UpdateResource();
		return Texture;
	}

	// Data appartient à l'appelant jusqu'au rappel de libération (tas).
	void UploadRoadTexture(UTexture2D* Texture, uint8* Data, int32 Width, int32 Height, int32 BytesPerPixel)
	{
		FUpdateTextureRegion2D* Region = new FUpdateTextureRegion2D(0, 0, 0, 0, Width, Height);
		Texture->UpdateTextureRegions(0, 1, Region, static_cast<uint32>(Width * BytesPerPixel), static_cast<uint32>(BytesPerPixel), Data,
			[](uint8* Src, const FUpdateTextureRegion2D* Regions)
			{
				FMemory::Free(Src);
				delete Regions;
			});
	}
}

UTexture2D* FRacingRoadTextures::CreateBlack()
{
	UTexture2D* Texture = CreateRoadTexture(1, 1, PF_B8G8R8A8);
	const uint8 Zero[4] = { 0, 0, 0, 255 };
	uint8* Copy = static_cast<uint8*>(FMemory::Malloc(4));
	FMemory::Memcpy(Copy, Zero, 4);
	UploadRoadTexture(Texture, Copy, 1, 1, 4);
	return Texture;
}

void FRacingRoadTextures::Update(const URacingHostSubsystem& Host, const rg_frame_view& View, const rg_road_overlay_info& Info, float RealDt)
{
	LogCooldown = FMath::Max(0.f, LogCooldown - RealDt);
	RubberSinceSend += RealDt;
	WaterSinceSend += RealDt;

	const bool bRubberInfo = Info.rubber_station_cells > 0 && Info.rubber_width > 0 && Info.rubber_height > 0;
	const bool bWaterInfo = Info.water_station_cells > 0 && Info.water_width > 0 && Info.water_height > 0;
	const uint32 RubberRevision = View.ground.rubber_revision;
	const uint32 WaterRevision = View.ground.water_revision;

	// Révision 0 ou info absente : pas de texture (la surface retombe sur la texture noire).
	if (!bRubberInfo || RubberRevision == 0) { bHasRubber = false; RubberW = RubberH = 0; }
	if (!bWaterInfo || WaterRevision == 0) { bHasWater = false; WaterW = WaterH = 0; }

	if (bRubberInfo && RubberRevision != 0 && RubberRevision != RubberSent && RubberSinceSend >= MinSendIntervalS)
	{
		TArray<uint8> Raw;
		const int32 Pixels = Info.rubber_width * Info.rubber_height;
		const int32 Size = Host.CopyRoadTexture(RG_ROAD_TEXTURE_RUBBER, Raw);
		if (Size == Pixels * 3 && Info.rubber_format == RG_TEXTURE_RGB8)
		{
			if (!Rubber || RubberW != Info.rubber_width || RubberH != Info.rubber_height)
			{
				Rubber = CreateRoadTexture(Info.rubber_width, Info.rubber_height, PF_B8G8R8A8);
			}
			uint8* Bgra = static_cast<uint8*>(FMemory::Malloc(static_cast<SIZE_T>(Pixels) * 4));
			RacingRoad::RgbToBgra(Raw.GetData(), Pixels, Bgra);
			UploadRoadTexture(Rubber, Bgra, Info.rubber_width, Info.rubber_height, 4);
			RubberW = Info.rubber_width;
			RubberH = Info.rubber_height;
			RubberSent = RubberRevision;
			RubberSinceSend = 0.f;
			bHasRubber = true;
			bLogPending = true;
		}
	}

	if (bWaterInfo && WaterRevision != 0 && WaterRevision != WaterSent && WaterSinceSend >= MinSendIntervalS)
	{
		TArray<uint8> Raw;
		const int32 Pixels = Info.water_width * Info.water_height;
		const int32 Size = Host.CopyRoadTexture(RG_ROAD_TEXTURE_WATER, Raw);
		if (Size == Pixels && Info.water_format == RG_TEXTURE_R8)
		{
			if (!Water || WaterW != Info.water_width || WaterH != Info.water_height)
			{
				Water = CreateRoadTexture(Info.water_width, Info.water_height, PF_G8);
			}
			uint8* Copy = static_cast<uint8*>(FMemory::Malloc(static_cast<SIZE_T>(Pixels)));
			FMemory::Memcpy(Copy, Raw.GetData(), Pixels);
			UploadRoadTexture(Water, Copy, Info.water_width, Info.water_height, 1);
			WaterW = Info.water_width;
			WaterH = Info.water_height;
			WaterSent = WaterRevision;
			WaterSinceSend = 0.f;
			bHasWater = true;
			bLogPending = true;
		}
	}

	if (bLogPending && LogCooldown <= 0.f)
	{
		UE_LOG(LogRacingRender, Log, TEXT("RG_ROAD textures gomme=%dx%d eau=%dx%d rev_gomme=%u rev_eau=%u"),
			RubberW, RubberH, WaterW, WaterH, RubberSent, WaterSent);
		bLogPending = false;
		LogCooldown = MinLogIntervalS;
	}
}
