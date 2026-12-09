#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingHostSubsystem.h"
#include "HostTestSettings.h"
#include "../RacingCarPawn.h"
#include "UObject/StrongObjectPtr.h"
#include "Engine/Engine.h"
#include "Engine/GameInstance.h"
#include "Engine/World.h"
#include "CollisionQueryParams.h"

#if WITH_DEV_AUTOMATION_TESTS && WITH_EDITOR

#include "Editor.h"
#include "FileHelpers.h"

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingHostAlignmentTest, "RacingGame.Host.Alignment",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

bool FRacingHostAlignmentTest::RunTest(const FString& Parameters)
{
	if (!TestTrue(TEXT("carte Sebring chargee"), FEditorFileUtils::LoadMap(TEXT("/Game/Maps/Sebring"), false, false))) return false;
	UWorld* World = GEditor ? GEditor->GetEditorWorldContext().World() : nullptr;
	if (!TestNotNull(TEXT("monde de l'editeur"), World)) return false;

	const FScopedHostSettings Scoped(TEXT("porsche_992_gt3_cup"), TEXT("sebring"));
	TStrongObjectPtr<UGameInstance> Instance(NewObject<UGameInstance>(GEngine));
	TStrongObjectPtr<URacingHostSubsystem> Host(NewObject<URacingHostSubsystem>(Instance.Get()));
	if (!TestTrue(TEXT("hote cree sans HWND, audio 0"), Host->CreateHost(nullptr, false))) return false;
	Host->SetKeyboardEnabled(false);   // sans entree
	if (!TestTrue(TEXT("hote demarre"), Host->StartHost()))
	{
		Host->DestroyHost();
		return false;
	}

	FActorSpawnParameters Params;
	Params.SpawnCollisionHandlingOverride = ESpawnActorCollisionHandlingMethod::AlwaysSpawn;
	ARacingCarPawn* Car = World->SpawnActor<ARacingCarPawn>(FVector::ZeroVector, FRotator::ZeroRotator, Params);
	bool bOk = TestNotNull(TEXT("voiture creee"), Car);
	if (bOk)
	{
		Car->SetDriveFromHost(false);
		Car->BindHost(Host.Get());
		const rg_session_info* Session = Host->GetSessionInfo();
		bOk = TestNotNull(TEXT("informations de session"), Session) && TestTrue(TEXT("voiture construite"), Car->BuildCar(*Session));
	}

	if (bOk)
	{
		// 2 s de temps reel : la physique tourne sur son thread, la voiture est posee image par image.
		for (int32 i = 0; i < 240; ++i)
		{
			if (const rg_frame_view* View = Host->TickHost(1.0f / 120.0f)) Car->Present(*View, 1.0f / 120.0f);
			FPlatformProcess::Sleep(1.0f / 120.0f);
		}

		FCollisionQueryParams Query(SCENE_QUERY_STAT(RacingAlignment), /*bTraceComplex*/ true, Car);
		double Worst = 0.0;
		for (int32 Wheel = 0; Wheel < 4; ++Wheel)
		{
			const FVector Center = Car->GetWheelCenter(Wheel);
			FHitResult Hit;
			const bool bHit = World->LineTraceSingleByChannel(Hit, Center + FVector(0, 0, 200), Center - FVector(0, 0, 2000), ECC_Visibility, Query);
			if (!TestTrue(*FString::Printf(TEXT("roue %d : sol sous le centre"), Wheel), bHit)) { bOk = false; continue; }
			const double Gap = FMath::Abs(Center.Z - Car->GetWheelRadiusCm() - Hit.ImpactPoint.Z);
			AddInfo(FString::Printf(TEXT("roue %d : centre z %.2f cm, impact z %.2f cm, ecart %.2f cm"), Wheel, Center.Z, Hit.ImpactPoint.Z, Gap));
			Worst = FMath::Max(Worst, Gap);
			TestTrue(*FString::Printf(TEXT("roue %d : ecart <= 10 cm"), Wheel), Gap <= 10.0);
		}
		AddInfo(FString::Printf(TEXT("ecart maximal d'alignement des quatre roues : %.2f cm"), Worst));
	}

	if (Car) Car->Destroy();
	Host->DestroyHost();
	return bOk;
}

#endif
