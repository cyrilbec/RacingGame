#include "RacingGameStrict.h"
#include "RacingTireSmoke.h"
#include "RacingRenderQuality.h"
#include "RacingRenderSettings.h"
#include "NiagaraComponent.h"

namespace RacingRender
{
	namespace
	{
		constexpr uint8 SmokeKind = 0;
		constexpr float CmPerM = 100.f;

		/** Fraction stable [0, 1[ tirée de la graine de l'hôte. */
		float Fraction(uint32 Seed, uint32 Salt) { return static_cast<float>(HashCombineFast(Seed, Salt) & 0xFFFFFFu) / 16777216.f; }
	}

	FTireSmokeOptions TireSmokePreset(int32 Quality)
	{
		static const FTireSmokeOptions Presets[4] = {
			{ 2, 0, 0, 1, 0 },   // Bas
			{ 3, 1, 1, 1, 1 },   // Moyen
			{ 5, 2, 2, 2, 1 },   // Haut
			{ 7, 2, 2, 3, 2 },   // Ultra
		};
		return Presets[FMath::Clamp(Quality, 0, 3)];
	}

	FTireSmokeOptions TireSmokeOptions()
	{
		FTireSmokeOptions O = TireSmokePreset(CurrentQuality());
		O.LifeSeconds = PresetOrSetting(RG_HOST_RENDER_SETTING_UNREAL_SMOKE_PERSISTENCE, O.LifeSeconds);
		O.Shading = PresetOrSetting(RG_HOST_RENDER_SETTING_UNREAL_SMOKE_SHADING, O.Shading);
		O.Motion = PresetOrSetting(RG_HOST_RENDER_SETTING_UNREAL_SMOKE_MOTION, O.Motion);
		O.Emission = PresetOrSetting(RG_HOST_RENDER_SETTING_UNREAL_SMOKE_EMISSION, O.Emission);
		O.Detail = PresetOrSetting(RG_HOST_RENDER_SETTING_UNREAL_SMOKE_DETAIL, O.Detail);
		return O;
	}

	void ApplyTireSmokeLook(UNiagaraComponent& Component, const rg_particle_look& Smoke, const FTireSmokeOptions& Options)
	{
		const float Life = static_cast<float>(FMath::Max(1, Options.LifeSeconds));
		// Plus la fumée dure, plus elle s'étale, monte lentement et s'éclaircit. Plus il y a de bouffées, plus chacune est légère.
		const float Longer = Life / FMath::Max(Smoke.lifetime_s, 0.1f);
		const float Grow = FMath::Pow(Longer, 0.4f);
		const float Opacity = Smoke.opacity_peak * FMath::Pow(Longer, -0.15f) * FMath::Pow(static_cast<float>(FMath::Max(1, Options.Emission)), -0.45f);
		Component.SetVariableFloat(FName(TEXT("User.Smoke_Life")), Life);
		Component.SetVariableFloat(FName(TEXT("User.Smoke_Gravity")), Smoke.gravity_mps2 * CmPerM * FMath::Pow(Longer, -0.8f));
		Component.SetVariableVec4(FName(TEXT("User.Smoke_SizeCurve")),
			FVector4(Smoke.size_start, Smoke.size_mid_t / FMath::Sqrt(FMath::Max(Longer, 1.f)), Smoke.size_mid, Smoke.size_end * Grow));
		Component.SetVariableVec2(FName(TEXT("User.Smoke_Fade")), FVector2D(Opacity, Smoke.fade));
	}

	void UpdateTireSmokeMotion(UNiagaraComponent& Component, const rg_frame_view& View, const FTireSmokeOptions& Options)
	{
		const bool bAir = Options.Motion >= 1, bWake = Options.Motion >= 2;
		// Vent au sol : une part du vent publié (m/s, repère Unreal), plus faible à hauteur de roue.
		const FVector Wind = bAir ? FVector(View.weather.wind_velocity.x, View.weather.wind_velocity.y, 0.0) * (0.6 * CmPerM) : FVector::ZeroVector;
		const rg_vec3& V = View.spray_cars.items[0].velocity;   // m/s
		const FVector Car = bWake ? FVector(V.x, V.y, V.z) * CmPerM : FVector::ZeroVector;
		// À l'arrêt le sillage est nul : sinon il retiendrait la fumée d'un patinage sur place.
		const float Wake = bWake ? 3.f * FMath::Clamp(static_cast<float>(Car.Size()) / 1500.f, 0.f, 1.f) : 0.f;
		Component.SetVariableVec3(FName(TEXT("User.SmokeAirVelocity")), Wind);
		Component.SetVariableFloat(FName(TEXT("User.SmokeTurbulence")), bAir ? 160.f : 0.f);
		Component.SetVariablePosition(FName(TEXT("User.SmokeCarPosition")), FVector(View.body.position.x, View.body.position.y, View.body.position.z));
		Component.SetVariableVec3(FName(TEXT("User.SmokeCarVelocity")), Car);
		Component.SetVariableFloat(FName(TEXT("User.SmokeWake")), Wake);
	}

	void SpreadTireSmoke(TArray<rg_particle_spawn>& Spawns, const FVector& CarVelocityCmS, float DeltaSeconds, int32 Emission)
	{
		if (Emission <= 1) return;
		const float Frame = FMath::Clamp(DeltaSeconds, 0.f, 0.05f);
		const FVector Across = FVector::CrossProduct(FVector::UpVector, CarVelocityCmS).GetSafeNormal();
		const int32 Original = Spawns.Num();
		for (int32 I = 0; I < Original; ++I)
		{
			const rg_particle_spawn Source = Spawns[I];
			if (Source.kind != SmokeKind) continue;
			for (int32 K = 0; K < Emission; ++K)
			{
				rg_particle_spawn S = Source;
				S.seed = K == 0 ? Source.seed : HashCombineFast(Source.seed, static_cast<uint32>(K));
				// Instant d'émission dans l'image écoulée : la voiture était d'autant plus en arrière.
				const float Back = Frame * (K + Fraction(S.seed, 1u)) / Emission;
				const float Side = (Fraction(S.seed, 2u) - 0.5f) * 24.f;   // largeur du pneu, cm
				const FVector Offset = Across * Side - CarVelocityCmS * Back;
				S.position.x += static_cast<float>(Offset.X);
				S.position.y += static_cast<float>(Offset.Y);
				S.position.z += static_cast<float>(Offset.Z) + Fraction(S.seed, 3u) * 8.f;
				S.velocity.x += (Fraction(S.seed, 4u) - 0.5f) * 80.f;
				S.velocity.y += (Fraction(S.seed, 5u) - 0.5f) * 80.f;
				S.velocity.z += Fraction(S.seed, 6u) * 40.f;
				if (K == 0) Spawns[I] = S;
				else Spawns.Add(S);
			}
		}
	}
}
