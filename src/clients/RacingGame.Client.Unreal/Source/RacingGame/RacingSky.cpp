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
	S.ExposureGain = FMath::Pow(2.f, -S.ExposureOffsetEv);
	S.StarVisibility = FMath::Clamp(Sky.star_visibility, 0.f, 1.f);
	const auto ToEngine = [](const rg_vec3& V) { return FVector(V.x, -V.y, V.z); };
	const FVector Moon = ToEngine(Sky.moon_direction);
	S.bMoonUp = Moon.SizeSquared() > 0.5f && Sky.moon_disc > 0.f && Sky.moon_illuminance_rel > 0.f;
	S.MoonDisc = S.bMoonUp ? FMath::Clamp(Sky.moon_disc, 0.f, 1.f) : 0.f;
	S.MoonColor = FLinearColor(Sky.moon_color.x, Sky.moon_color.y, Sky.moon_color.z, 1.f);
	if (S.bMoonUp)
	{
		S.ToMoon = Moon.GetSafeNormal(1e-6f, FVector::UpVector);
		S.MoonRotation = (-S.ToMoon).Rotation();
		S.MoonIlluminanceRel = Sky.moon_illuminance_rel;
		// Même loi de phase que SkyDriver.cs de Godot : on retrouve l'éclat de surface de la pleine lune.
		const float CosPhase = FMath::Clamp(-FVector::DotProduct(S.ToSun, S.ToMoon), -1.f, 1.f);
		const float PhaseDeg = FMath::RadiansToDegrees(FMath::Acos(CosPhase));
		const float PhaseFactor = FMath::Pow(10.f, -0.4f * (0.026f * PhaseDeg + 4e-9f * PhaseDeg * PhaseDeg * PhaseDeg * PhaseDeg));
		S.MoonSurface = S.MoonIlluminanceRel / FMath::Max(PhaseFactor, 1e-3f);
	}
	// Quaternion ISO (x, y, z, w) : colonnes de la matrice = images des axes, converties comme une direction.
	const FQuat Q(Sky.celestial_rotation.x, Sky.celestial_rotation.y, Sky.celestial_rotation.z, Sky.celestial_rotation.w);
	const auto Column = [&Q](const FVector& Axis) { const FVector V = Q.RotateVector(Axis); return FVector(V.X, -V.Y, V.Z); };
	if (Q.SizeSquared() > 0.5f)
	{
		S.CelX = Column(FVector(1, 0, 0));
		S.CelY = Column(FVector(0, 1, 0));
		S.CelZ = Column(FVector(0, 0, 1));
	}
	return S;
}

float RacingSky::CloudVeil(float Cover)
{
	const float T = FMath::Clamp((Cover - 0.3f) / 0.6f, 0.f, 1.f);
	return 1.f - T * T * (3.f - 2.f * T);
}

void RacingSky::ExposureRange(float OffsetEv, float& OutMin, float& OutMax)
{
	// Marge vers le bas : piste sombre, ombres et ciel couvert sont bien sous les 15 EV du plein soleil.
	OutMin = 15.f + OffsetEv - 3.f;
	OutMax = 15.f + OffsetEv + 0.5f;
}

bool RacingSky::NeedsRecapture(const FVector& Last, const FVector& Now)
{
	return FVector::DotProduct(Last, Now) < FMath::Cos(FMath::DegreesToRadians(0.5f));
}
