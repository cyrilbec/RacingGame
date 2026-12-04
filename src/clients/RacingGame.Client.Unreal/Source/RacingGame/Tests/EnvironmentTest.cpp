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
		TestEqual(TEXT("description par defaut"), Env->Describe(), FString(TEXT("couverture=0.000 pluie=0.000 brouillard=0.005 chaleur=0.000")));
	}
	World->DestroyWorld(false);
	return bOk;
}

#endif
