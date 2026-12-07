#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingRoadTextures.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingRoadBgraTest, "RacingGame.Road.Bgra",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

bool FRacingRoadBgraTest::RunTest(const FString& Parameters)
{
	const uint8 Rgb[6] = { 10, 20, 30, 1, 2, 3 };
	uint8 Bgra[8] = {};
	RacingRoad::RgbToBgra(Rgb, 2, Bgra);
	const uint8 Expected[8] = { 30, 20, 10, 255, 3, 2, 1, 255 };
	bool bOk = true;
	for (int32 i = 0; i < 8; ++i)
	{
		bOk &= TestEqual(FString::Printf(TEXT("octet %d"), i), static_cast<int32>(Bgra[i]), static_cast<int32>(Expected[i]));
	}
	return bOk;
}

#endif
