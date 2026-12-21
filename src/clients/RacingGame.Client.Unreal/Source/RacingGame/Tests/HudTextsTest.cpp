#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingHudTexts.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingHudTextsTest, "RacingGame.Hud.TextCache",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

namespace
{
	void SetText(uint8 (&Items)[32], const char* Text) { FMemory::Memzero(Items); FMemory::Memcpy(Items, Text, FCStringAnsi::Strlen(Text)); }
	void SetText16(uint8 (&Items)[16], const char* Text) { FMemory::Memzero(Items); FMemory::Memcpy(Items, Text, FCStringAnsi::Strlen(Text)); }
}

/**
 * Valeurs affichées constantes sur 300 images : aucun texte recomposé après la première image ; une valeur qui bouge sous l'arrondi affiché
 * non plus ; une valeur affichée qui change en recompose un seul. Les textes restent ceux de l'ancien formatage.
 */
bool FRacingHudTextsTest::RunTest(const FString& Parameters)
{
	const TUniquePtr<rg_frame_view> View = MakeUnique<rg_frame_view>();
	FMemory::Memzero(*View);
	FRacingHudTexts Texts;
	SetText(View->hud.speed.items, "123 km/h");
	SetText(View->hud.steering.items, "VOLANT 12°G");
	SetText(View->hud.road_wheels.items, "ROUES 1,2°G");
	View->race.visible = 1;
	SetText16(View->race.position.items, "P3/9");
	SetText(View->race.standings_lines.items[0].items, " 1 Vous           Tête");
	View->tyres.aero_count = 2;
	View->tyres.aero_openings = { 0.5f, 0.25f, 0.f, 0.f };
	View->powertrain.push_to_pass_present = 1;
	View->powertrain.push_to_pass_remaining_seconds = 12.34f;
	View->powertrain.hybrid_present = 1;
	View->powertrain.hybrid_energy01 = 0.5f;
	View->powertrain.hybrid_energy_kj = 1200.f;
	View->powertrain.hybrid_power_kw = -40.f;
	const float Optimal[4] = { 80.f, 100.f, 78.f, 98.f };
	bool bFlat = false;

	auto Present = [&](float Mean, float Wear, int32 PauseState)
	{
		Texts.Utf8(FRacingHudTexts::EField::Speed, View->hud.speed.items);
		Texts.SteeringLine(View->hud);
		Texts.StageLine(View->hud.stage, 600);
		Texts.Aero(View->tyres);
		Texts.Powertrain(View->powertrain);
		for (int32 Wheel = 0; Wheel < 4; ++Wheel)
		{
			Texts.TyreTemperature(Wheel, Mean);
			Texts.TyreWear(Wheel, Wear, 0.f, bFlat);
		}
		Texts.OptimalWindows(true, true, Optimal);
		Texts.Pause(PauseState, 2.4f);
		Texts.Utf8(FRacingHudTexts::EField::RacePosition, View->race.position.items);
		Texts.Utf8(FRacingHudTexts::RaceLine(0), View->race.standings_lines.items[0].items);
	};

	Present(85.f, 0.5f, 0);
	const int32 First = Texts.Rebuilds();
	TestTrue(TEXT("premiere image : les textes sont composes"), First > 0);
	for (int32 Frame = 0; Frame < 300; ++Frame) Present(85.f, 0.5f, 0);
	TestEqual(TEXT("valeurs constantes : aucun reformatage"), Texts.Rebuilds(), First);

	// Sous l'arrondi affiché (85,2 → 84,8 : « 85° » ; 50,2 → 49,8 % : « 50% ») : toujours rien.
	for (int32 Frame = 0; Frame < 300; ++Frame) Present(85.f + 0.2f * ((Frame & 1) ? 1.f : -1.f), 0.5f + 0.002f * ((Frame & 1) ? 1.f : -1.f), 0);
	TestEqual(TEXT("valeur affichee inchangee : aucun reformatage"), Texts.Rebuilds(), First);

	const int32 Before = Texts.Rebuilds();
	Present(86.f, 0.5f, 0);
	TestEqual(TEXT("une temperature affichee change : quatre textes (une par roue)"), Texts.Rebuilds(), Before + 4);

	// Mêmes textes que l'ancien formatage.
	TestEqual(TEXT("vitesse"), Texts.Utf8(FRacingHudTexts::EField::Speed, View->hud.speed.items), FString(TEXT("123 km/h")));
	TestEqual(TEXT("volant"), Texts.SteeringLine(View->hud), FString(TEXT("VOLANT 12°G · ROUES 1,2°G")));
	TestEqual(TEXT("horloge"), Texts.StageLine(View->hud.stage, 600), FString(TEXT("  10:00")));
	TestEqual(TEXT("aero"), Texts.Aero(View->tyres), FString(TEXT("AÉRO  50 %  ·  25 %")));
	TestEqual(TEXT("groupe motopropulseur"), Texts.Powertrain(View->powertrain), FString(TEXT("P2P  12,3 s · prêt   CHARGE  50 % (1200 kJ) · -40 kW")));
	TestEqual(TEXT("temperature"), Texts.TyreTemperature(0, 86.f), FString(TEXT("86°")));
	TestEqual(TEXT("temperature absente"), Texts.TyreTemperature(1, std::numeric_limits<float>::quiet_NaN()), FString(TEXT("—°")));
	TestEqual(TEXT("usure"), Texts.TyreWear(2, 0.5f, 0.f, bFlat), FString(TEXT("50%")));
	TestEqual(TEXT("usure et plat"), Texts.TyreWear(3, 0.25f, 1.3f, bFlat), FString(TEXT("25% · plat 1,3")));
	TestTrue(TEXT("plat affiche"), bFlat);
	TestEqual(TEXT("fenetres"), Texts.OptimalWindows(true, false, Optimal), FString(TEXT("AV 80–100 · AR — °C")));
	TestEqual(TEXT("reprise"), Texts.Pause(2, 2.4f), FString(TEXT("Reprise dans 3")));
	TestEqual(TEXT("position de course"), Texts.Utf8(FRacingHudTexts::EField::RacePosition, View->race.position.items), FString(TEXT("P3/9")));
	TestEqual(TEXT("ligne du classement"), Texts.Utf8(FRacingHudTexts::RaceLine(0), View->race.standings_lines.items[0].items), FString(TEXT(" 1 Vous           Tête")));
	TestEqual(TEXT("course : pas de bandeau"), Texts.Pause(0, 0.f), FString());
	return true;
}

#endif
