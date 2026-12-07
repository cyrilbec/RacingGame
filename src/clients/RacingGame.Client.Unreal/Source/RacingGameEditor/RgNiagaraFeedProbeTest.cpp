#include "Misc/AutomationTest.h"
#include "Misc/App.h"
#include "Misc/PackageName.h"
#include "RgBuildNiagaraCommandlet.h"

// Sonde d'alimentation (plan 81, prompt 01). Sans rendu (-nullrhi, cas de tools/unreal/test.ps1) ou sans la ressource
// NS_RgProbe (construite par -run=RgBuildNiagara), le test est ignoré. Preuve : lancer sans -nullrhi, voir « RG_NIAGARA premier lot ».
IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRgNiagaraFeedProbeTest, "RacingGame.Niagara.FeedProbe", EAutomationTestFlags::EditorContext | EAutomationTestFlags::EngineFilter)

bool FRgNiagaraFeedProbeTest::RunTest(const FString& Parameters)
{
	const FString Probe = TEXT("/Game/Generated/Niagara/NS_RgProbe");
	if (!FApp::CanEverRender() || !FPackageName::DoesPackageExist(Probe))
	{
		AddInfo(TEXT("sonde Niagara ignorée : pas de rendu ou ressource absente"));
		return true;
	}
	TestEqual(TEXT("alimentation par lot"), URgBuildNiagaraCommandlet::Feed(Probe), 0);
	return true;
}
