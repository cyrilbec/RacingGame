#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingExhaustHaze.h"
#include "../RacingRender.h"
#include "../RacingRenderSettings.h"
#include "Components/SceneComponent.h"
#include "Engine/World.h"
#include "GameFramework/Actor.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingRenderExhaustTest, "RacingGame.Render.Exhaust",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

/** ExhaustHaze (contrat-unreal.md, prompt 07) : composant créé si v = 1, absent si 0 ; intensité k = clamp(0,25 + 0,75 x accélérateur), nulle sans régime ni vitesse. */
bool FRacingRenderExhaustTest::RunTest(const FString& Parameters)
{
	constexpr float Tol = 1e-6f;
	TestEqual(TEXT("k plein gaz"), URacingExhaustHaze::Compute(1.f, 5000.f, 30.f), 1.f, Tol);
	TestEqual(TEXT("k pied levé"), URacingExhaustHaze::Compute(0.f, 5000.f, 30.f), 0.25f, Tol);
	TestEqual(TEXT("k mi-gaz"), URacingExhaustHaze::Compute(0.5f, 5000.f, 30.f), 0.625f, Tol);
	TestEqual(TEXT("k borné"), URacingExhaustHaze::Compute(3.f, 5000.f, 30.f), 1.f, Tol);
	TestEqual(TEXT("k nul à l'arrêt"), URacingExhaustHaze::Compute(1.f, 5000.f, 0.f), 0.f, Tol);
	TestEqual(TEXT("k nul sans régime"), URacingExhaustHaze::Compute(1.f, 0.f, 30.f), 0.f, Tol);

	UWorld* World = UWorld::CreateWorld(EWorldType::Game, false);
	if (!TestNotNull(TEXT("monde"), World)) return false;
	AActor* Owner = World->SpawnActor<AActor>();
	USceneComponent* Root = NewObject<USceneComponent>(Owner, TEXT("Root"));
	Owner->SetRootComponent(Root);
	Root->RegisterComponent();

	const int32 Saved = RacingRender::Setting(RG_HOST_RENDER_SETTING_EXHAUST_HAZE);
	RacingRender::SetSetting(RG_HOST_RENDER_SETTING_EXHAUST_HAZE, 0);
	TestEqual(TEXT("réglage 0"), URacingExhaustHaze::EffectiveSetting(), 0);
	TestNull(TEXT("v = 0 : composant absent"), URacingExhaustHaze::Create(Owner, Root, FVector::ZeroVector, URacingExhaustHaze::EffectiveSetting()));
	RacingRender::SetSetting(RG_HOST_RENDER_SETTING_EXHAUST_HAZE, 1);
	TestEqual(TEXT("réglage 1"), URacingExhaustHaze::EffectiveSetting(), 1);
	URacingExhaustHaze* Haze = URacingExhaustHaze::Create(Owner, Root, FVector(0.0, 0.0, 10.0), URacingExhaustHaze::EffectiveSetting());
	if (TestNotNull(TEXT("v = 1 : composant créé"), Haze))
	{
		Haze->Present(1.f, 5000.f, 30.f, FVector(500.0, 0.0, 0.0));
		TestTrue(TEXT("visible en roulant"), Haze->IsVisible());
		TestEqual(TEXT("intensité publiée"), Haze->GetStrength(), 1.f, Tol);
		const FVector Normal = Haze->GetComponentQuat().GetAxisZ();
		TestTrue(TEXT("plan tourné vers la caméra, vertical"), FVector::DotProduct(Normal, FVector::ForwardVector) > 0.99 && FMath::Abs(Normal.Z) < 1e-3);
		Haze->Present(1.f, 5000.f, 0.f, FVector(500.0, 0.0, 0.0));
		TestFalse(TEXT("caché à l'arrêt"), Haze->IsVisible());
	}
	RacingRender::SetSetting(RG_HOST_RENDER_SETTING_EXHAUST_HAZE, Saved);
	World->DestroyWorld(false);
	return true;
}

#endif
