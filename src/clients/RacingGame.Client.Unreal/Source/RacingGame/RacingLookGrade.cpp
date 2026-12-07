#include "RacingGameStrict.h"
#include "RacingLookGrade.h"
#include "RacingRender.h"
#include "Engine/Texture.h"
#include "UObject/UObjectGlobals.h"

namespace RacingLook
{
	void ApplyGrade(FPostProcessSettings& S, int32 Choice)
	{
		if (Choice < 0) Choice = 1;
		if (Choice == 0)
		{
			S.bOverride_ColorGradingLUT = false;
			S.bOverride_ColorGradingIntensity = false;
			S.ColorGradingLUT = nullptr;
			return;
		}
		const TCHAR* Path = Choice == 1 ? TEXT("/Game/Generated/Look/T_RgLut_Diffusion.T_RgLut_Diffusion") : TEXT("/Game/Generated/Look/T_RgLut_Film.T_RgLut_Film");
		UTexture* Lut = LoadObject<UTexture>(nullptr, Path);
		if (!Lut)
		{
			UE_LOG(LogRacingRender, Warning, TEXT("RG_RENDER table d'etalonnage absente : %s"), Path);
			S.bOverride_ColorGradingLUT = false;
			return;
		}
		S.bOverride_ColorGradingLUT = true;
		S.ColorGradingLUT = Lut;
		S.bOverride_ColorGradingIntensity = true;
		S.ColorGradingIntensity = 1.f;
	}
}
