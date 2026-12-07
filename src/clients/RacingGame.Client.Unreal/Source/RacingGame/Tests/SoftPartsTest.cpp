#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingCarSoftParts.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingSoftPartsTest, "RacingGame.Car.SoftParts",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

/**
 * Harnais et filet : valeurs calculées avec DriverBodyDynamics et WindowNetDynamics (C#, ceux de Godot) sur la même suite
 * d'entrées, axes du modèle (m/s², m).
 */
bool FRacingSoftPartsTest::RunTest(const FString& Parameters)
{
	constexpr float G = 9.80665f;
	FRacingDriverBody Driver;
	FRacingWindowNet Net;
	auto Run = [&](int32 Count, const FVector3f& Force, float Dt)
	{
		for (int32 i = 0; i < Count; ++i) { Driver.Step(Dt, Force); Net.Step(Dt, Force); }
	};
	auto Check = [&](const TCHAR* What, const FVector3f& Head, const FVector3f& Torso, const FVector3f& Center, float Ripple)
	{
		TestTrue(FString::Printf(TEXT("%s : tete %s"), What, *Driver.HeadOffset().ToString()), Driver.HeadOffset().Equals(Head, 1e-5f));
		TestTrue(FString::Printf(TEXT("%s : torse %s"), What, *Driver.TorsoOffset().ToString()), Driver.TorsoOffset().Equals(Torso, 1e-5f));
		TestTrue(FString::Printf(TEXT("%s : filet %s"), What, *Net.CenterOffset().ToString()), Net.CenterOffset().Equals(Center, 1e-5f));
		TestNearlyEqual(FString::Printf(TEXT("%s : ondulation"), What), Net.Ripple(), Ripple, 1e-6f);
	};
	Run(1, FVector3f(0.f, G, 0.f), 1.f / 60.f);
	Check(TEXT("repos"), FVector3f::ZeroVector, FVector3f::ZeroVector, FVector3f::ZeroVector, 0.f);
	// Freinage de 12 m/s² : tête, torse et filet partent vers l'avant (-Z).
	Run(6, FVector3f(0.f, G, 12.f), 1.f / 60.f);
	Check(TEXT("freinage 0,1 s"), FVector3f(0.f, 0.f, -0.020416569f), FVector3f(0.f, 0.f, -0.012249942f), FVector3f(0.f, 0.f, -0.0052490598f), 0.f);
	Run(60, FVector3f(0.f, G, 12.f), 1.f / 60.f);
	Check(TEXT("freinage 1,1 s"), FVector3f(0.f, 0.f, -0.029189646f), FVector3f(0.f, 0.f, -0.01751379f), FVector3f(0.f, 0.f, -0.003647926f), 0.f);
	Run(9, FVector3f(-15.f, G + 8.f, 0.f), 1.f / 60.f);
	Check(TEXT("virage et bosse"), FVector3f(0.048614f, -0.011866541f, 0.0012208524f), FVector3f(0.0291684f, -0.0071199248f, 0.00073251146f),
		FVector3f(0.009718314f, -0.0014367616f, 0.00028886474f), -0.0002867622f);
	Run(30, FVector3f(-80.f, G - 40.f, 90.f), 0.05f);
	Check(TEXT("butees"), FVector3f(0.12f, 0.049626708f, -0.12f), FVector3f(0.072000004f, 0.029776026f, -0.072000004f),
		FVector3f(0.02f, 0.008443429f, -0.015198221f), -1.0233013e-07f);
	Run(1, FVector3f(NAN, 0.f, 0.f), 0.05f);
	Check(TEXT("entree non finie"), FVector3f::ZeroVector, FVector3f::ZeroVector, FVector3f::ZeroVector, 0.f);
	// ISO (x avant, y gauche, z haut) vers axes du modèle (x droite, y haut, z arrière).
	TestTrue(TEXT("axes"), FRacingCarSoftParts::ForceInModel(rg_vec3{ 1.f, 2.f, 3.f }).Equals(FVector3f(-2.f, 3.f, -1.f), 0.f));
	return true;
}

#endif
