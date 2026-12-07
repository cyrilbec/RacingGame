#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingHostSubsystem.h"
#include "HostTestSettings.h"
#include "UObject/StrongObjectPtr.h"
#include "Engine/Engine.h"
#include "Engine/GameInstance.h"
#include "Misc/FileHelper.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingHostSessionPathTest, "RacingGame.Host.SessionPath",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

bool FRacingHostSessionPathTest::RunTest(const FString& Parameters)
{
	// Requête de session (version 1, énumérations numériques) : une autre voiture que celle des essais précédents.
	const FString Vehicle = TEXT("mercedes_amg_gt3");
	const FString Stage = TEXT("imola_2024");
	const FString Json = FString::Printf(TEXT("{\"version\":1,\"vehicleId\":\"%s\",\"stageId\":\"%s\",\"rubberLevel\":0,\"opponents\":[],")
		TEXT("\"conditions\":{\"preset\":0,\"intensity\":0,\"seed\":0,\"timeScale\":1,\"initialWater\":4,\"tireCompound\":null}}"), *Vehicle, *Stage);

	// Identifiants des réglages vides : seul -session= désigne la partie.
	const FString Dir = FPaths::Combine(FPaths::ProjectIntermediateDir(), TEXT("RacingHostTest"), TEXT("session"));
	const FString SessionFile = FPaths::Combine(Dir, TEXT("session-request.json"));
	if (!TestTrue(TEXT("requete ecrite"), FFileHelper::SaveStringToFile(Json, *SessionFile, FFileHelper::EEncodingOptions::ForceUTF8WithoutBOM))) return false;
	const FScopedHostSettings Scoped(FString(), FString(), SessionFile);

	TStrongObjectPtr<UGameInstance> Instance(NewObject<UGameInstance>(GEngine));
	TStrongObjectPtr<URacingHostSubsystem> Host(NewObject<URacingHostSubsystem>(Instance.Get()));

	FString ResolvedVehicle, ResolvedStage;
	bool bOk = TestTrue(TEXT("rg_session_resolve"), Host->ResolveSession(ResolvedVehicle, ResolvedStage));
	if (bOk)
	{
		TestEqual(TEXT("vehicule resolu"), ResolvedVehicle, Vehicle);
		TestEqual(TEXT("circuit resolu"), ResolvedStage, Stage);
		bOk = TestTrue(TEXT("hote cree par -session"), Host->CreateHost(nullptr, false));
	}
	if (bOk)
	{
		bOk = TestTrue(TEXT("hote demarre"), Host->StartHost());
		const rg_session_info* Info = Host->GetSessionInfo();
		if (TestNotNull(TEXT("informations de session"), Info))
		{
			TestEqual(TEXT("vehicule de la session"), FString(UTF8_TO_TCHAR(Info->vehicle.id)), Vehicle);
		}
	}
	Host->DestroyHost();
	IFileManager::Get().DeleteDirectory(*Dir, false, true);
	return bOk;
}

#endif
