#include "RacingCarSurface.h"

namespace
{
	constexpr float CrushForFullScratch = 0.05f;
	constexpr float FrontSpeedThresholdMps = 15.f;

	// Ordre de DamageZone (simulation), indice de rg_damage_view.crush_meters.
	enum EZone { ZoneFront, ZoneFrontLeft, ZoneFrontRight, ZoneLeft, ZoneRight, ZoneRearLeft, ZoneRearRight, ZoneRear };
	// HostSurfaceKind : herbe 2, gravier 3, sable 4, terre 5 = hors piste.
	constexpr int32 SurfaceTarmacWet = 1, SurfaceFirstOffRoad = 2, SurfaceLastOffRoad = 5;
	constexpr int32 PresenceBrakeDiscs = 1 << 3, PresenceEmissions = 1 << 7;

	float Clamp01(float V) { return FMath::Clamp(V, 0.f, 1.f); }
	float ScratchOf(float A, float B, float C) { return Clamp01(FMath::Max3(A, B, C) / CrushForFullScratch); }

	/** Dépôt de face au-delà de 15 m/s : level += (1 - level) v dt / ReferenceM. */
	float Deposit(float Level, float SpeedMps, float Dt, float ReferenceM)
	{
		if (!(SpeedMps > FrontSpeedThresholdMps) || !FMath::IsFinite(SpeedMps)) return Level;
		return Clamp01(Level + (1.f - Level) * SpeedMps * Dt / ReferenceM);
	}
}

FRacingDiscGlow FRacingCarSurfaceState::DiscGlow(float TemperatureC)
{
	FRacingDiscGlow Result;
	if (!FMath::IsFinite(TemperatureC)) return Result;
	const float G = FMath::SmoothStep(450.f, 900.f, TemperatureC);
	if (G <= 0.f) return Result;
	const FLinearColor DarkRed(0.6f, 0.05f, 0.f), Orange(1.f, 0.35f, 0.05f), YellowWhite(1.f, 0.65f, 0.3f);
	Result.Color = TemperatureC < 750.f
		? FMath::Lerp(DarkRed, Orange, Clamp01((TemperatureC - 450.f) / 300.f))
		: FMath::Lerp(Orange, YellowWhite, Clamp01((TemperatureC - 750.f) / 200.f));
	Result.Color.A = 1.f;
	Result.Energy = 6.f * G * G;
	return Result;
}

float FRacingCarSurfaceState::DirtLevel() const
{
	return Clamp01(FMath::Max3(Spray, Front * 0.7f, Top));
}

void FRacingCarSurfaceState::Step(const rg_frame_view& View, float Dt)
{
	if (!FMath::IsFinite(Dt) || Dt < 0.f) Dt = 0.f;
	const float SignedSpeed = FMath::IsFinite(View.dynamics.speed_mps) ? View.dynamics.speed_mps : 0.f;
	const float Speed = FMath::Abs(SignedSpeed);
	const float Rain = FMath::IsFinite(View.weather.rain01) ? Clamp01(View.weather.rain01) : 0.f;

	int32 Valid = 0, Off = 0;
	bool bWetTarmac = false;
	if ((View.tyres.presence & PresenceEmissions) != 0)
	{
		for (int32 i = 0; i < 4; ++i)
		{
			++Valid;
			const int32 Surface = View.tyres.emissions.items[i].surface;
			if (Surface >= SurfaceFirstOffRoad && Surface <= SurfaceLastOffRoad) ++Off;
			else if (Surface == SurfaceTarmacWet) bWetTarmac = true;
		}
	}
	const float OffShare = Valid == 0 ? 0.f : static_cast<float>(Off) / Valid;
	const float WetTrack = bWetTarmac || Rain > 0.05f ? 1.f : 0.f;

	const float D = Speed * Dt;
	Spray = Clamp01(Spray + D * (1.f / 300000.f + OffShare / 400.f + WetTrack / 40000.f));
	Front = Clamp01(Front + D / 150000.f);
	Top = Clamp01(Top + D * OffShare / 2000.f - Dt * Rain / 600.f);
	Dust = Clamp01(Dust + D / 100000.f);
	Bugs = Deposit(Bugs, SignedSpeed, Dt, 150000.f);
	if (Off == 0) Rubber = Deposit(Rubber, SignedSpeed, Dt, 300000.f);

	const float Target = Clamp01(Rain * 1.5f + OffShare * WetTrack * 0.5f);
	const float Tau = Target > Wet ? 20.f : 180.f / (1.f + Speed / 30.f);
	Wet = Clamp01(Wet + (Target - Wet) * (1.f - FMath::Exp(-Dt / Tau)));

	const float* Crush = View.damage.crush_meters.items;
	Scratch = FVector4f(
		ScratchOf(Crush[ZoneFront], Crush[ZoneFrontLeft], Crush[ZoneFrontRight]),
		ScratchOf(Crush[ZoneRear], Crush[ZoneRearLeft], Crush[ZoneRearRight]),
		ScratchOf(Crush[ZoneLeft], Crush[ZoneFrontLeft], Crush[ZoneRearLeft]),
		ScratchOf(Crush[ZoneRight], Crush[ZoneFrontRight], Crush[ZoneRearRight]));

	const bool bDiscsKnown = (View.tyres.presence & PresenceBrakeDiscs) != 0;
	const float Discs[4] = { View.tyres.brake_disc_temperature_c.x, View.tyres.brake_disc_temperature_c.y,
		View.tyres.brake_disc_temperature_c.z, View.tyres.brake_disc_temperature_c.w };
	for (int32 i = 0; i < 4; ++i) Glow[i] = bDiscsKnown ? DiscGlow(Discs[i]) : FRacingDiscGlow();
}
