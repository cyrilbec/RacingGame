#include "Misc/AutomationTest.h"
#include "../RacingCarSurface.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingCarSurfaceTest, "RacingGame.Car.Surface",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

// Valeurs attendues calculees a la main depuis les formules de Godot (Vehicle/VehicleSurfaceState.cs).
bool FRacingCarSurfaceTest::RunTest(const FString& Parameters)
{
	constexpr float Tol = 1e-5f;

	// Incandescence : g = smoothstep(450, 900, T), energie 6 g^2, couleur par morceaux (750, 950).
	struct FCase { float T, R, G, B, Energy; };
	const FCase Cases[] = {
		{ 400.f, 0.f, 0.f, 0.f, 0.f },
		{ 675.f, 0.9f, 0.275f, 0.0375f, 1.5f },     // g = 0,5 ; 3/4 du rouge sombre vers l'orange
		{ 900.f, 1.f, 0.575f, 0.2375f, 6.f },       // g = 1 ; 3/4 de l'orange vers le blanc jaune
		{ 1000.f, 1.f, 0.65f, 0.3f, 6.f },
	};
	for (const FCase& C : Cases)
	{
		const FRacingDiscGlow G = FRacingCarSurfaceState::DiscGlow(C.T);
		const FString At = FString::Printf(TEXT(" a %.0f C"), C.T);
		TestNearlyEqual(*(TEXT("rouge") + At), G.Color.R, C.R, Tol);
		TestNearlyEqual(*(TEXT("vert") + At), G.Color.G, C.G, Tol);
		TestNearlyEqual(*(TEXT("bleu") + At), G.Color.B, C.B, Tol);
		TestNearlyEqual(*(TEXT("energie") + At), G.Energy, C.Energy, Tol);
	}

	const auto Run = [](FRacingCarSurfaceState& State, const rg_frame_view& View, int32 Steps)
	{
		for (int32 i = 0; i < Steps; ++i) State.Step(View, 0.1f);
	};
	TUniquePtr<rg_frame_view> View = MakeUnique<rg_frame_view>();

	// 60 s a 30 m/s sous pluie 0,5, roues sans surface publiee : 1800 m.
	{
		FMemory::Memzero(*View);
		View->dynamics.speed_mps = 30.f;
		View->weather.rain01 = 0.5f;
		FRacingCarSurfaceState State;
		Run(State, *View, 600);
		TestNearlyEqual(TEXT("pluie : projections"), State.Spray, 0.051f, Tol);       // 1800 (1/300000 + 1/40000)
		TestNearlyEqual(TEXT("pluie : avant"), State.Front, 0.012f, Tol);             // 1800 / 150000
		TestNearlyEqual(TEXT("pluie : dessus"), State.Top, 0.f, Tol);
		TestNearlyEqual(TEXT("pluie : poussiere de frein"), State.Dust, 0.018f, Tol); // 1800 / 100000
		TestNearlyEqual(TEXT("pluie : mouille"), State.Wet, 0.7126597f, Tol);         // 0,75 (1 - e^-3)
		TestNearlyEqual(TEXT("pluie : insectes"), State.Bugs, 0.0119284f, Tol);       // 1 - (1 - 2e-5)^600
		TestNearlyEqual(TEXT("pluie : gomme"), State.Rubber, 0.0059821f, Tol);        // 1 - (1 - 1e-5)^600
		TestNearlyEqual(TEXT("pluie : salete"), State.DirtLevel(), 0.051f, Tol);

		// Sechage ensuite : 10 s a 30 m/s sans pluie, constante 180 / (1 + 1) = 90 s.
		State.Wet = 0.5f;
		View->weather.rain01 = 0.f;
		Run(State, *View, 100);
		TestNearlyEqual(TEXT("sechage : mouille"), State.Wet, 0.4474197f, Tol);       // 0,5 e^(-1/9)
	}

	// 10 s a 30 m/s hors piste (4 roues sur gravier), temps sec : 300 m.
	{
		FMemory::Memzero(*View);
		View->dynamics.speed_mps = -30.f;   // marche arriere : la salete suit la valeur absolue, pas les insectes
		View->tyres.presence = 1 << 7;
		for (int32 i = 0; i < 4; ++i) View->tyres.emissions.items[i].surface = 3;
		FRacingCarSurfaceState State;
		Run(State, *View, 100);
		TestNearlyEqual(TEXT("gravier : projections"), State.Spray, 0.751f, Tol);     // 300 (1/300000 + 1/400)
		TestNearlyEqual(TEXT("gravier : avant"), State.Front, 0.002f, Tol);
		TestNearlyEqual(TEXT("gravier : dessus"), State.Top, 0.15f, Tol);             // 300 / 2000
		TestNearlyEqual(TEXT("gravier : poussiere de frein"), State.Dust, 0.003f, Tol);
		TestNearlyEqual(TEXT("gravier : mouille"), State.Wet, 0.f, Tol);
		TestNearlyEqual(TEXT("gravier : insectes (recul)"), State.Bugs, 0.f, Tol);
		TestNearlyEqual(TEXT("gravier : gomme"), State.Rubber, 0.f, Tol);
		State.Reset();
		View->dynamics.speed_mps = 30.f;
		Run(State, *View, 100);
		TestNearlyEqual(TEXT("gravier : insectes"), State.Bugs, 0.0019980f, Tol);     // 1 - (1 - 2e-5)^100
	}

	// Rayures (zones Front 0, FrontLeft 1, Left 3 ; pleine a 0,05 m) et disques de l'image (presence, bit 3).
	{
		FMemory::Memzero(*View);
		View->damage.crush_meters.items[0] = 0.025f;
		View->damage.crush_meters.items[1] = 0.01f;
		View->damage.crush_meters.items[3] = 0.1f;
		View->tyres.brake_disc_temperature_c = { 400.f, 675.f, 900.f, 1000.f };
		FRacingCarSurfaceState State;
		State.Step(*View, 0.1f);
		TestNearlyEqual(TEXT("rayures : avant"), State.Scratch.X, 0.5f, Tol);
		TestNearlyEqual(TEXT("rayures : arriere"), State.Scratch.Y, 0.f, Tol);
		TestNearlyEqual(TEXT("rayures : gauche"), State.Scratch.Z, 1.f, Tol);
		TestNearlyEqual(TEXT("rayures : droite"), State.Scratch.W, 0.f, Tol);
		TestNearlyEqual(TEXT("disques absents"), State.Glow[2].Energy, 0.f, Tol);
		View->tyres.presence = 1 << 3;
		State.Step(*View, 0.1f);
		TestNearlyEqual(TEXT("disque AvG"), State.Glow[0].Energy, 0.f, Tol);
		TestNearlyEqual(TEXT("disque AvD"), State.Glow[1].Energy, 1.5f, Tol);
		TestNearlyEqual(TEXT("disque ArG"), State.Glow[2].Energy, 6.f, Tol);
		TestNearlyEqual(TEXT("disque ArD"), State.Glow[3].Color.G, 0.65f, Tol);
	}
	return true;
}

#endif
