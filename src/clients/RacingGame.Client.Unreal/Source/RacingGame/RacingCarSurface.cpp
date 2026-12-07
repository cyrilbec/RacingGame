#include "RacingGameStrict.h"
#include "RacingCarSurface.h"

float FRacingCarSurfaceState::DirtLevel() const
{
	return FMath::Clamp(FMath::Max3(Spray, Front * 0.7f, Top), 0.f, 1.f);
}

void FRacingCarSurfaceState::Apply(const rg_vehicle_surface_view& S)
{
	Spray = S.spray; Front = S.front; Top = S.top; Wet = S.wet;
	Dust = S.dust; Scratch = S.scratch; Bugs = S.bugs; Rubber = S.rubber;
	for (int32 i = 0; i < 4; ++i)
	{
		const rg_hud_color_f& G = S.disc_glow.items[i];
		Glow[i].Color = FLinearColor(G.r, G.g, G.b, 1.f);
		Glow[i].Energy = G.energy;
	}
}
