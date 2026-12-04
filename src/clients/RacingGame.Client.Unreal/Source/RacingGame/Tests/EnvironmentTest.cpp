#include "Misc/AutomationTest.h"
#include "../RacingEnvironment.h"
#include "Components/DirectionalLightComponent.h"
#include "Engine/World.h"
#include "Engine/Engine.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingEnvironmentSunTest, "RacingGame.Environment.Sun",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

bool FRacingEnvironmentSunTest::RunTest(const FString& Parameters)
{
	UWorld* World = UWorld::CreateWorld(EWorldType::Game, false);
	if (!TestNotNull(TEXT("monde"), World)) return false;
	ARacingEnvironment* Env = World->SpawnActor<ARacingEnvironment>();
	bool bOk = TestNotNull(TEXT("environnement"), Env);
	if (bOk)
	{
		const FVector ToSun = -Env->Sun->GetForwardVector();
		const FVector Expected(0.5534, 0.3761, 0.7431);
		TestTrue(*FString::Printf(TEXT("direction vers le soleil %s"), *ToSun.ToString()), ToSun.Equals(Expected, 1e-3));
		TestEqual(TEXT("description par defaut"), Env->Describe(), FString(TEXT("couverture=0.300 pluie=0.000 brouillard=0.005 chaleur=0.000")));
	}
	World->DestroyWorld(false);
	return bOk;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingEnvironmentWeatherTest, "RacingGame.Environment.Weather",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

bool FRacingEnvironmentWeatherTest::RunTest(const FString& Parameters)
{
	const float N = NAN;
	rg_weather_view W = {};
	{
		FRacingWeatherState S; W.cloud_cover01 = 0.6f;
		RacingWeather::Step(S, W, N, N, N, 0.01f);
		TestEqual(TEXT("Cover premiere image"), S.Cover, 0.6f, 1e-4f);
		TestEqual(TEXT("Excess"), S.Excess, 0.5f, 1e-4f);
	}
	{
		FRacingWeatherState S; W.cloud_cover01 = 0.f;
		RacingWeather::Step(S, W, N, N, N, 0.01f);
		W.cloud_cover01 = 1.f;
		RacingWeather::Step(S, W, N, N, N, 10.f);
		TestEqual(TEXT("Cover lissee"), S.Cover, 0.632f, 0.001f);
	}
	{
		FRacingWeatherState S; W.cloud_cover01 = 0.f; W.look.fog_density = 0.f;
		RacingWeather::Step(S, W, N, N, N, 0.01f);
		TestEqual(TEXT("brouillard defaut"), S.FogDensity, 0.0053f, 1e-5f);
		W.look.fog_density = 0.00353f;
		RacingWeather::Step(S, W, N, N, N, 0.01f);
		TestEqual(TEXT("brouillard hote"), S.FogDensity, 0.0353f, 1e-4f);
		W.look.fog_density = 0.f;
		RacingWeather::Step(S, W, N, 1.f, N, 0.01f);
		TestEqual(TEXT("brouillard pluie"), S.FogDensity, 0.0353f, 0.0005f);
	}
	{
		FRacingWeatherState S; W = {}; W.air_temperature_c = 35.f;
		RacingWeather::Step(S, W, N, N, N, 0.01f);
		TestEqual(TEXT("Heat"), S.Heat, 1.f, 1e-4f);
		FRacingWeatherState S2;
		RacingWeather::Step(S2, W, 1.f, N, N, 0.01f);
		TestEqual(TEXT("Heat couvert"), S2.Heat, 0.2f, 1e-4f);
		RacingWeather::Step(S, W, N, N, 0.7f, 0.01f);
		TestEqual(TEXT("Heat force"), S.Heat, 0.7f, 1e-4f);
	}
	return true;
}

#endif
