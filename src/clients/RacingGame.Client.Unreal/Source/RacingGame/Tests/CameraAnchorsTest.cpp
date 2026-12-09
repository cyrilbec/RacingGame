#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingHostSubsystem.h"
#include "HostTestSettings.h"
#include "../RacingCarPawn.h"
#include "UObject/StrongObjectPtr.h"
#include "Engine/Engine.h"
#include "Engine/GameInstance.h"
#include "Engine/World.h"

#if WITH_DEV_AUTOMATION_TESTS && WITH_EDITOR

#include "Editor.h"
#include "FileHelpers.h"

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingCameraAnchorsTest, "RacingGame.Host.CameraAnchors",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

/** Chaque voiture de content/vehicles : ancrages lus sur model.tscn, transmis à l'hôte, vue intérieure atteinte par « vue suivante ». */
bool FRacingCameraAnchorsTest::RunTest(const FString& Parameters)
{
	if (!TestTrue(TEXT("carte Sebring chargee"), FEditorFileUtils::LoadMap(TEXT("/Game/Maps/Sebring"), false, false))) return false;
	UWorld* World = GEditor ? GEditor->GetEditorWorldContext().World() : nullptr;
	if (!TestNotNull(TEXT("monde de l'editeur"), World)) return false;

	const FString Vehicles = FPaths::Combine(URacingHostSettings::ResolveProjectPath(GetDefault<URacingHostSettings>()->ContentRoot), TEXT("vehicles"));
	TArray<FString> Ids;
	IFileManager::Get().FindFiles(Ids, *FPaths::Combine(Vehicles, TEXT("*")), false, true);
	Ids.RemoveAll([&](const FString& Id) { return !FPaths::FileExists(FPaths::Combine(Vehicles, Id, TEXT("vehicle.json"))); });
	bool bOk = TestTrue(TEXT("voitures trouvees"), Ids.Num() > 0);
	for (const FString& Id : Ids)
	{
		const FScopedHostSettings Scoped(Id, TEXT("sebring"));
		TStrongObjectPtr<UGameInstance> Instance(NewObject<UGameInstance>(GEngine));
		TStrongObjectPtr<URacingHostSubsystem> Host(NewObject<URacingHostSubsystem>(Instance.Get()));
		if (!TestTrue(*(Id + TEXT(" : hote cree")), Host->CreateHost(nullptr, false))) { bOk = false; continue; }
		Host->SetKeyboardEnabled(false);
		ARacingCarPawn* Car = nullptr;
		if (TestTrue(*(Id + TEXT(" : hote demarre")), Host->StartHost()))
		{
			FActorSpawnParameters Params;
			Params.SpawnCollisionHandlingOverride = ESpawnActorCollisionHandlingMethod::AlwaysSpawn;
			Car = World->SpawnActor<ARacingCarPawn>(FVector::ZeroVector, FRotator::ZeroRotator, Params);
		}
		if (!Car || !Host->GetSessionInfo())
		{
			bOk = false;
			Host->DestroyHost();
			continue;
		}
		Car->SetDriveFromHost(false);
		Car->BindHost(Host.Get());
		bool bCar = TestTrue(*(Id + TEXT(" : voiture construite")), Car->BuildCar(*Host->GetSessionInfo()))
			&& TestTrue(*(Id + TEXT(" : oeil du pilote (DriverEye)")), Car->HasInterior());
		auto Frames = [&](int32 Count, const rg_frame_view*& Last)
		{
			for (int32 i = 0; i < Count; ++i)
			{
				rg_vec3 BoxMin, BoxMax;
				if (Car->GetBodyBoundsIso(BoxMin, BoxMax)) Host->SetBodyBounds(BoxMin, BoxMax);
				Host->SetAnchors(Car->GetAnchors());
				if (const rg_frame_view* View = Host->TickHost(1.0f / 60.0f)) { Car->Present(*View, 1.0f / 60.0f); Last = View; }
				FPlatformProcess::Sleep(1.0f / 120.0f);
			}
		};
		const rg_frame_view* View = nullptr;
		if (bCar)
		{
			Frames(90, View);
			const rg_camera_anchors& A = Car->GetAnchors();
			rg_vec3 BoxMin, BoxMax;
			bCar &= TestTrue(*(Id + TEXT(" : boite de caisse publiee a l'hote")), Car->GetBodyBoundsIso(BoxMin, BoxMax));
			AddInfo(FString::Printf(TEXT("%s : oeil ISO (%.3f, %.3f, %.3f) m, caisse (%.3f, %.3f, %.3f) a (%.3f, %.3f, %.3f), retroviseurs %d"), *Id,
				A.interior.x, A.interior.y, A.interior.z, BoxMin.x, BoxMin.y, BoxMin.z, BoxMax.x, BoxMax.y, BoxMax.z, (A.flags & RG_ANCHOR_SIDE_MIRRORS) ? 1 : 0));
			// Siège à gauche (y ISO positif), dans la boîte de la caisse, à hauteur d'yeux au-dessus du centre de masse.
			bCar &= TestTrue(*(Id + TEXT(" : oeil dans l'habitacle")), A.interior.x > BoxMin.x && A.interior.x < BoxMax.x
				&& A.interior.y > 0.1f && A.interior.y < 0.6f && A.interior.z > 0.2f && A.interior.z < 1.2f);
			int32 Interior = -1;
			for (int32 Step = 0; Step < 3 && View && View->camera.view_index != 2; ++Step)
			{
				Host->SendAction(1);   // HostAction.NextCameraView
				Frames(8, View);
			}
			if (View && View->camera.view_index == 2)
			{
				const FVector Eye = Car->GetActorTransform().TransformPosition(FVector(A.interior.x, -A.interior.y, A.interior.z) * 100.0);
				const double Gap = FVector::Dist(FVector(View->camera.pose.position.x, View->camera.pose.position.y, View->camera.pose.position.z), Eye);
				AddInfo(FString::Printf(TEXT("%s : vue interieure, camera a %.1f cm de l'oeil, champ %.1f deg"), *Id, Gap, View->camera.fov_degrees));
				Interior = 2;
				bCar &= TestTrue(*(Id + TEXT(" : camera a moins de 25 cm de l'oeil (siege, tete)")), Gap < 25.0);
			}
			bCar &= TestEqual(*(Id + TEXT(" : vue interieure atteinte")), Interior, 2);
		}
		bOk &= bCar;
		Car->Destroy();
		Host->DestroyHost();
	}
	return bOk;
}

#endif
