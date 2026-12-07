#include "../RacingGameStrict.h"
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
	// Le lissage de couverture et le mirage sont testés par l'hôte ; ici : application de view.weather_fx, forçages et brouillard.
	rg_weather_view W = {};
	rg_weather_fx_view Fx = {};
	{
		FRacingWeatherState S; Fx.cloud_cover01 = 0.6f; Fx.heat_haze01 = 0.4f;
		RacingWeather::Apply(S, W, Fx, N, N, N);
		TestEqual(TEXT("Cover publiee"), S.Cover, 0.6f, 1e-4f);
		TestEqual(TEXT("Heat publie"), S.Heat, 0.4f, 1e-4f);
		RacingWeather::Apply(S, W, Fx, 0.2f, N, 0.7f);
		TestEqual(TEXT("Cover forcee"), S.Cover, 0.2f, 1e-4f);
		TestEqual(TEXT("Heat force"), S.Heat, 0.7f, 1e-4f);
	}
	{
		FRacingWeatherState S; RacingWeather::Apply(S, W, Fx, N, N, N);
		TestEqual(TEXT("vue absente : soleil sec"), S.SunFactor, 1.f, 1e-5f);
		W.look.sun_factor = 0.6f; W.look.cloud_weight = 0.5f; W.look.ambient_color_weight = 0.275f;
		RacingWeather::Apply(S, W, Fx, N, N, N);
		TestEqual(TEXT("facteur soleil publie"), S.SunFactor, 0.6f, 1e-5f);
		TestEqual(TEXT("poids des nuages publie"), S.CloudWeight, 0.5f, 1e-5f);
		TestEqual(TEXT("poids de la couleur ambiante publie"), S.AmbientColorWeight, 0.275f, 1e-5f);
		W.look = {};
	}
	{
		FRacingWeatherState S; W.look.fog_density = 0.f;
		RacingWeather::Apply(S, W, Fx, N, N, N);
		TestEqual(TEXT("brouillard defaut"), S.FogDensity, 0.0053f, 1e-5f);
		W.look.fog_density = 0.00353f;
		RacingWeather::Apply(S, W, Fx, N, N, N);
		TestEqual(TEXT("brouillard hote"), S.FogDensity, 0.0353f, 1e-4f);
		W.look.fog_density = 0.f;
		RacingWeather::Apply(S, W, Fx, N, 1.f, N);
		TestEqual(TEXT("brouillard pluie"), S.FogDensity, 0.0353f, 0.0005f);
	}
	return true;
}

#endif
