#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingHostSubsystem.h"
#include "HostTestSettings.h"
#include "UObject/StrongObjectPtr.h"
#include "Engine/Engine.h"
#include "Engine/GameInstance.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingHostLifecycleTest, "RacingGame.Host.Lifecycle",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

bool FRacingHostLifecycleTest::RunTest(const FString& Parameters)
{
	const FScopedHostSettings Scoped(TEXT("porsche_992_gt3_cup"), TEXT("imola_2024"));
	// Un sous-système exige une GameInstance comme Outer.
	TStrongObjectPtr<UGameInstance> Instance(NewObject<UGameInstance>(GEngine));
	TStrongObjectPtr<URacingHostSubsystem> Host(NewObject<URacingHostSubsystem>(Instance.Get()));
	if (!TestTrue(TEXT("hote cree sans HWND, audio 0"), Host->CreateHost(nullptr, false))) return false;
	if (!TestTrue(TEXT("hote demarre"), Host->StartHost()))
	{
		Host->DestroyHost();
		return false;
	}

	int64 LastTick = 0;
	for (int32 i = 0; i < 240; ++i)
	{
		const rg_frame_view* View = Host->TickHost(1.0f / 120.0f);
		if (!TestNotNull(TEXT("tick"), View)) break;
		LastTick = View->tick;
		FPlatformProcess::Sleep(1.0f / 120.0f);   // la physique tourne en temps reel sur son thread
	}
	TestTrue(TEXT("tick final > 0"), LastTick > 0);
	AddInfo(FString::Printf(TEXT("tick final = %lld"), LastTick));

	Host->DestroyHost();
	TestFalse(TEXT("hote detruit"), Host->HasHost());
	Host->DestroyHost();   // idempotent
	return true;
}

#endif
