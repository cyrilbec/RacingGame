#include "RacingGameStrict.h"
#include "RacingGroundFields.h"
#include "RacingHostSubsystem.h"
#include "RacingRender.h"
#include "Engine/Texture2D.h"
#include "HAL/IConsoleManager.h"
#include "Materials/MaterialInstanceDynamic.h"

// Constantes de classe définies hors de la classe exportée (C2487).
const int32 FRacingGroundFields::GrassTexels = RG_GROUND_FIELD_TEXELS;
const int32 FRacingGroundFields::RutTexels = RG_SOIL_RUT_TEXELS;
const float FRacingGroundFields::GrassTexelMeters = RG_GRASS_TEXEL_MILLIMETERS * 0.001f;
const float FRacingGroundFields::RutTexelMeters = RG_RUT_TEXEL_MILLIMETERS * 0.001f;
const int32 FRacingGroundFields::VergeTexels = RG_VERGE_TEXELS;
const float FRacingGroundFields::VergeWindowMeters = RG_VERGE_WINDOW_METERS;
const float FRacingGroundFields::VergeMaxMeters = RG_VERGE_MAX_METERS;

namespace
{
	TAutoConsoleVariable<int32> CVarGroundFields(TEXT("rg.GroundFields"), 1,
		TEXT("Herbe ecrasee et ornieres publiees par l'hote : 1 actif (defaut), 0 coupe."), ECVF_Default);

	constexpr float MinSendIntervalS = 0.1f;

	UTexture2D* CreateField(int32 Size, EPixelFormat Format)
	{
		UTexture2D* Texture = UTexture2D::CreateTransient(Size, Size, Format);
		Texture->SRGB = false;
		Texture->Filter = TF_Bilinear;
		Texture->AddressX = TA_Clamp;
		Texture->AddressY = TA_Clamp;
		Texture->NeverStream = true;
		Texture->UpdateResource();
		return Texture;
	}

	// Data appartient à l'appelant jusqu'au rappel de libération (tas).
	void Upload(UTexture2D* Texture, uint8* Data, int32 Size, int32 BytesPerPixel)
	{
		FUpdateTextureRegion2D* Region = new FUpdateTextureRegion2D(0, 0, 0, 0, Size, Size);
		Texture->UpdateTextureRegions(0, 1, Region, static_cast<uint32>(Size * BytesPerPixel), static_cast<uint32>(BytesPerPixel), Data,
			[](uint8* Src, const FUpdateTextureRegion2D* Regions)
			{
				FMemory::Free(Src);
				delete Regions;
			});
	}
}

bool FRacingGroundFields::EffectOn()
{
	return CVarGroundFields.GetValueOnGameThread() != 0;
}

void FRacingGroundFields::RgbaToBgra(const uint8* Rgba, int32 Pixels, uint8* Bgra)
{
	for (int32 i = 0; i < Pixels; ++i)
	{
		Bgra[4 * i + 0] = Rgba[4 * i + 2];
		Bgra[4 * i + 1] = Rgba[4 * i + 1];
		Bgra[4 * i + 2] = Rgba[4 * i + 0];
		Bgra[4 * i + 3] = Rgba[4 * i + 3];
	}
}

void FRacingGroundFields::Update(const URacingHostSubsystem& Host, const rg_frame_view& View, float RealDt)
{
	GrassSince += RealDt;
	RutSince += RealDt;
	const rg_effects_view& Effects = View.effects;
	if (Effects.grass_damage_revision == 0) bHasGrass = false;
	if (Effects.soil_rut_revision == 0) bHasRuts = false;
	bool bChanged = false;

	if (Effects.grass_damage_revision != 0 && Effects.grass_damage_revision != GrassSent && GrassSince >= MinSendIntervalS)
	{
		TArray<uint8> Raw;
		const int32 Pixels = GrassTexels * GrassTexels;
		if (Host.CopyRoadTexture(RG_ROAD_TEXTURE_GRASS_DAMAGE, Raw) == Pixels * 4)
		{
			if (!Grass) Grass = CreateField(GrassTexels, PF_B8G8R8A8);
			uint8* Bgra = static_cast<uint8*>(FMemory::Malloc(static_cast<SIZE_T>(Pixels) * 4));
			RgbaToBgra(Raw.GetData(), Pixels, Bgra);
			Upload(Grass, Bgra, GrassTexels, 4);
			GrassSent = Effects.grass_damage_revision;
			GrassSince = 0.f;
			bHasGrass = true;
			bChanged = true;
		}
	}
	if (Effects.soil_rut_revision != 0 && Effects.soil_rut_revision != RutSent && RutSince >= MinSendIntervalS)
	{
		TArray<uint8> Raw;
		const int32 Pixels = RutTexels * RutTexels;
		if (Host.CopyRoadTexture(RG_ROAD_TEXTURE_SOIL_RUTS, Raw) == Pixels)
		{
			if (!Ruts) Ruts = CreateField(RutTexels, PF_G8);
			uint8* Copy = static_cast<uint8*>(FMemory::Malloc(static_cast<SIZE_T>(Pixels)));
			FMemory::Memcpy(Copy, Raw.GetData(), Pixels);
			Upload(Ruts, Copy, RutTexels, 1);
			RutSent = Effects.soil_rut_revision;
			RutSince = 0.f;
			bHasRuts = true;
			bChanged = true;
		}
	}
	// Bas-côtés : état (12 octets : origine X, origine Y, révision), puis la carte quand la révision change.
	VergeSince += RealDt;
	if (VergeSince >= MinSendIntervalS)
	{
		VergeSince = 0.f;
		TArray<uint8> State;
		if (Host.CopyRoadTexture(RG_ROAD_TEXTURE_VERGE_STATE, State) == 12)
		{
			float Ox, Oy;
			uint32 Revision;
			FMemory::Memcpy(&Ox, State.GetData(), 4);
			FMemory::Memcpy(&Oy, State.GetData() + 4, 4);
			FMemory::Memcpy(&Revision, State.GetData() + 8, 4);
			if (Revision != 0 && Revision != VergeSent)
			{
				TArray<uint8> Raw;
				const int32 Pixels = VergeTexels * VergeTexels;
				if (Host.CopyRoadTexture(RG_ROAD_TEXTURE_VERGE, Raw) == Pixels)
				{
					if (!Verge) Verge = CreateField(VergeTexels, PF_G8);
					uint8* Copy = static_cast<uint8*>(FMemory::Malloc(static_cast<SIZE_T>(Pixels)));
					FMemory::Memcpy(Copy, Raw.GetData(), Pixels);
					Upload(Verge, Copy, VergeTexels, 1);
					VergeSent = Revision;
					VergeOrigin = FVector2f(Ox, Oy);
					bHasVerge = true;
					bChanged = true;
				}
			}
		}
	}
	// Comme Godot : l'origine est reprise quand une texture est relue (les deux fenêtres partagent la même origine).
	if (bChanged) Origin = FVector2f(Effects.ground_field_origin_meters.x, Effects.ground_field_origin_meters.y);
}

FLinearColor FRacingGroundFields::GrassWindow() const
{
	return bHasGrass && Grass && EffectOn() ? FLinearColor(Origin.X, Origin.Y, GrassTexels * GrassTexelMeters, GrassTexelMeters)
		: FLinearColor(0.f, 0.f, 0.f, GrassTexelMeters);
}

FLinearColor FRacingGroundFields::RutWindow() const
{
	return bHasRuts && Ruts && EffectOn() ? FLinearColor(Origin.X, Origin.Y, RutTexels * RutTexelMeters, RutTexelMeters)
		: FLinearColor(0.f, 0.f, 0.f, RutTexelMeters);
}

FLinearColor FRacingGroundFields::VergeWindow() const
{
	return bHasVerge && Verge && EffectOn() ? FLinearColor(VergeOrigin.X, VergeOrigin.Y, VergeWindowMeters, VergeMaxMeters) : FLinearColor(0.f, 0.f, 0.f, VergeMaxMeters);
}

void FRacingGroundFields::Apply(UMaterialInstanceDynamic* Material, bool bGround) const
{
	if (!Material) return;
	if (Verge) Material->SetTextureParameterValue(bGround ? TEXT("GroundVergeTex") : TEXT("VergeTex"), Verge);
	Material->SetVectorParameterValue(bGround ? TEXT("GroundVergeWindow") : TEXT("VergeWindow"), VergeWindow());
	if (Grass) Material->SetTextureParameterValue(bGround ? TEXT("GroundGrassTex") : TEXT("DamageTex"), Grass);
	Material->SetVectorParameterValue(bGround ? TEXT("GroundGrassWindow") : TEXT("DamageWindow"), GrassWindow());
	if (!bGround) return;
	if (Ruts) Material->SetTextureParameterValue(TEXT("GroundRutTex"), Ruts);
	Material->SetVectorParameterValue(TEXT("GroundRutWindow"), RutWindow());
}
