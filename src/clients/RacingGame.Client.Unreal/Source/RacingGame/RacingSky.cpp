#include "RacingGameStrict.h"
#include "RacingSky.h"

FRacingSkyState RacingSky::Evaluate(const rg_sky_view& Sky)
{
	FRacingSkyState S;
	if (Sky.mode == 0) return S;
	S.bActive = true;
	S.ToSun = FVector(Sky.sun_direction.x, -Sky.sun_direction.y, Sky.sun_direction.z).GetSafeNormal(1e-6f, FVector::UpVector);
	S.SunRotation = (-S.ToSun).Rotation();
	S.SunScale = FMath::Clamp(Sky.sun_disc, 0.f, 1.f);
	const float TMax = FMath::Max3(Sky.sun_transmittance.x, Sky.sun_transmittance.y, FMath::Max(Sky.sun_transmittance.z, 1e-6f));
	S.DirectionalTint = FLinearColor(Sky.sun_transmittance.x / TMax, Sky.sun_transmittance.y / TMax, Sky.sun_transmittance.z / TMax, 1.f);
	S.SkyIlluminance = FMath::Max(Sky.sky_illuminance_rel, 0.f);
	S.ExposureOffsetEv = FMath::Min(Sky.exposure_offset_ev, 0.f);
	return S;
}

void RacingSky::ExposureRange(float OffsetEv, float& OutMin, float& OutMax)
{
	OutMin = 15.f + OffsetEv - 0.5f;
	OutMax = 15.f + OffsetEv + 0.5f;
}

bool RacingSky::NeedsRecapture(const FVector& Last, const FVector& Now)
{
	return FVector::DotProduct(Last, Now) < FMath::Cos(FMath::DegreesToRadians(0.5f));
}
