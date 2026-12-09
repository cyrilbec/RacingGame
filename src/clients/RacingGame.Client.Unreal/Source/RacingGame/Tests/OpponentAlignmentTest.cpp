#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingHostSubsystem.h"
#include "HostTestSettings.h"
#include "../RacingOpponentPawn.h"
#include "UObject/StrongObjectPtr.h"
#include "Engine/Engine.h"
#include "Engine/GameInstance.h"
#include "Engine/World.h"
#include "CollisionQueryParams.h"
#include "Misc/FileHelper.h"

#if WITH_DEV_AUTOMATION_TESTS && WITH_EDITOR

#include "Editor.h"
#include "FileHelpers.h"

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingOpponentAlignmentTest, "RacingGame.Host.Opponents",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

bool FRacingOpponentAlignmentTest::RunTest(const FString& Parameters)
{
	if (!TestTrue(TEXT("carte Sebring chargee"), FEditorFileUtils::LoadMap(TEXT("/Game/Maps/Sebring"), false, false))) return false;
	UWorld* World = GEditor ? GEditor->GetEditorWorldContext().World() : nullptr;
	if (!TestNotNull(TEXT("monde de l'editeur"), World)) return false;

	const FString Json = TEXT("{\"version\":1,\"vehicleId\":\"porsche_992_gt3_cup\",\"stageId\":\"sebring\",\"rubberLevel\":0,")
		TEXT("\"opponents\":[\"mercedes_amg_gt3\",\"2024_porsche_992_gt3_r\",\"porsche_992_gt3_cup\"],")
		TEXT("\"conditions\":{\"preset\":0,\"intensity\":0,\"seed\":0,\"timeScale\":1,\"initialWater\":4,\"tireCompound\":null}}");
	const FString Dir = FPaths::Combine(FPaths::ProjectIntermediateDir(), TEXT("RacingHostTest"), TEXT("opponents"));
	const FString SessionFile = FPaths::Combine(Dir, TEXT("session-request.json"));
	if (!TestTrue(TEXT("requete ecrite"), FFileHelper::SaveStringToFile(Json, *SessionFile, FFileHelper::EEncodingOptions::ForceUTF8WithoutBOM))) return false;
	const FScopedHostSettings Scoped(FString(), FString(), SessionFile);

	TStrongObjectPtr<UGameInstance> Instance(NewObject<UGameInstance>(GEngine));
	TStrongObjectPtr<URacingHostSubsystem> Host(NewObject<URacingHostSubsystem>(Instance.Get()));
	if (!TestTrue(TEXT("hote cree sans HWND, audio 0"), Host->CreateHost(nullptr, false))) return false;
	Host->SetKeyboardEnabled(false);
	bool bOk = TestTrue(TEXT("hote demarre"), Host->StartHost());
	const rg_session_info* Session = Host->GetSessionInfo();
	bOk = bOk && TestNotNull(TEXT("informations de session"), Session) && TestEqual(TEXT("adversaires de la session"), Session->opponent_count, 3);

	TArray<ARacingOpponentPawn*> Cars;
	FActorSpawnParameters Params;
	Params.SpawnCollisionHandlingOverride = ESpawnActorCollisionHandlingMethod::AlwaysSpawn;
	for (int32 i = 0; bOk && i < 3; ++i)
	{
		ARacingOpponentPawn* Car = World->SpawnActor<ARacingOpponentPawn>(FVector::ZeroVector, FRotator::ZeroRotator, Params);
		bOk = TestNotNull(TEXT("adversaire cree"), Car) && TestTrue(TEXT("adversaire construit"), Car->Build(*Host.Get(), i));
		if (Car) Cars.Add(Car);
	}

	const rg_frame_view* Last = nullptr;
	for (int32 i = 0; bOk && i < 240; ++i)
	{
		if (const rg_frame_view* View = Host->TickHost(1.0f / 120.0f)) Last = View;
		FPlatformProcess::Sleep(1.0f / 120.0f);
	}
	bOk = bOk && TestNotNull(TEXT("image de l'hote"), Last) && TestEqual(TEXT("adversaires publies"), static_cast<int32>(Last->opponent_count), 3);

	if (bOk)
	{
		for (int32 i = 0; i < Cars.Num(); ++i) Cars[i]->Present(Last->opponents.items[i]);
		FCollisionQueryParams Query(SCENE_QUERY_STAT(RacingOpponents), /*bTraceComplex*/ true);
		for (const ARacingOpponentPawn* Car : Cars) Query.AddIgnoredActor(Car);
		for (int32 i = 0; i < Cars.Num(); ++i)
		{
			const rg_vehicle_visual_info* Visual = Host->GetVehicleVisual(i + 1);
			if (!TestNotNull(TEXT("visuel de l'adversaire"), Visual)) { bOk = false; continue; }
			for (int32 Wheel = 0; Wheel < 4; ++Wheel)
			{
				const FVector Center = Cars[i]->GetWheelCenter(Wheel);
				const double RadiusCm = 100.0 * (Wheel < 2 ? Visual->front_wheel_radius_m : Session->opponents[i].wheel_radius_m);
				FHitResult Hit;
				const bool bHit = World->LineTraceSingleByChannel(Hit, Center + FVector(0, 0, 200), Center - FVector(0, 0, 2000), ECC_Visibility, Query);
				if (!TestTrue(*FString::Printf(TEXT("adversaire %d roue %d : sol sous le centre"), i, Wheel), bHit)) { bOk = false; continue; }
				const double Gap = FMath::Abs(Center.Z - RadiusCm - Hit.ImpactPoint.Z);
				AddInfo(FString::Printf(TEXT("adversaire %d roue %d : ecart au sol %.2f cm"), i, Wheel, Gap));
				bOk &= TestTrue(*FString::Printf(TEXT("adversaire %d roue %d : ecart <= 10 cm"), i, Wheel), Gap <= 10.0);
			}
		}
	}

	for (ARacingOpponentPawn* Car : Cars) Car->Destroy();
	Host->DestroyHost();
	IFileManager::Get().DeleteDirectory(*Dir, false, true);
	return bOk;
}

#endif
