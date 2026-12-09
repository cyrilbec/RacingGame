#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingHostSubsystem.h"
#include "HostTestSettings.h"
#include "../RacingCarPawn.h"
#include "Misc/FileHelper.h"
#include "UObject/StrongObjectPtr.h"
#include "Engine/Engine.h"
#include "Engine/GameInstance.h"
#include "Engine/World.h"

#if WITH_DEV_AUTOMATION_TESTS && WITH_EDITOR

#include "Editor.h"
#include "FileHelpers.h"

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingWiperGeometryTest, "RacingGame.Host.Wipers",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

/**
 * Chaque voiture de content/vehicles : géométrie des balais lue sur le modèle et plausible, balais publiés par l'hôte et
 * construits sur la voiture ; la touche liée à « changer de mode » (deux appuis : lent) fait balayer les angles et les nœuds.
 */
bool FRacingWiperGeometryTest::RunTest(const FString& Parameters)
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
		// Profil clavier d'essai : seule la touche H, liée à « Essuie-glace : changer de mode ».
		const FString Profiles = FString::Printf(TEXT("{\"version\":1,\"activeProfileId\":\"11111111-2222-3333-4444-555555555555\",\"profiles\":[{")
			TEXT("\"version\":1,\"id\":\"11111111-2222-3333-4444-555555555555\",\"name\":\"Essai\",\"transmission\":\"Automatic\",\"clutch\":\"Assisted\",")
			TEXT("\"bindings\":[{\"action\":{\"kind\":\"WiperModeCycle\",\"gear\":0},\"primary\":{\"device\":{\"backend\":\"keyboard\",")
			TEXT("\"instanceId\":\"physical\",\"productId\":\"\",\"name\":\"Clavier\"},\"code\":%d,\"behavior\":\"Momentary\"}}]}]}"), static_cast<int32>(RG_KEY_H));
		FFileHelper::SaveStringToFile(Profiles, *FPaths::Combine(Scoped.TempDir, TEXT("userdata/controls/controls-profiles.json")),
			FFileHelper::EEncodingOptions::ForceUTF8WithoutBOM);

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
		const rg_session_info* Session = Host->GetSessionInfo();
		const rg_vehicle_visual_info* Visual = Host->GetVehicleVisual(0);
		if (!Car || !Session || !Visual || Visual->wiper_count <= 0)
		{
			bOk = TestTrue(*(Id + TEXT(" : voiture et balais declares")), false);
			if (Car) Car->Destroy();
			Host->DestroyHost();
			continue;
		}
		const int32 Declared = Visual->wiper_count;
		rg_wiper_geometry Geometry;
		RacingVehicleScene::FScene Scene;
		bool bCar = TestTrue(*(Id + TEXT(" : description du vehicule lue")), Host->DescribeVehicle(Id, Scene))
			&& TestTrue(*(Id + TEXT(" : geometrie lue sur le modele")), ARacingCarPawn::ReadWiperGeometry(Session->vehicle, *Visual, Scene, Geometry));
		for (int32 i = 0; bCar && i < Geometry.blade_count; ++i)
		{
			const rg_wiper_blade_geometry& Blade = Geometry.blades[i];
			const rg_vec3& P = Blade.pivot_body_m;
			// Normale de la vitre (+y de son repère) ramenée à la caisse : vers l'avant et le haut.
			const FQuat Q(Blade.glass_from_body.x, Blade.glass_from_body.y, Blade.glass_from_body.z, Blade.glass_from_body.w);
			const FVector Normal = Q.Inverse().RotateVector(FVector(0.0, 1.0, 0.0));
			AddInfo(FString::Printf(TEXT("%s balai %d : pivot ISO (%.3f, %.3f, %.3f) m, normale de vitre (%.3f, %.3f, %.3f)"), *Id, i,
				P.x, P.y, P.z, Normal.X, Normal.Y, Normal.Z));
			// Au pied du pare-brise : devant le milieu des essieux, entre 0,4 et 1,2 m du sol, dans la largeur de la caisse.
			bCar &= TestTrue(*(Id + TEXT(" : pivot au pied du pare-brise")), P.x > 0.2f && P.x < 1.6f && FMath::Abs(P.y) < 0.9f && P.z > 0.4f && P.z < 1.2f);
			bCar &= TestTrue(*(Id + TEXT(" : vitre inclinee vers l'avant et le haut")), Normal.X > 0.2 && Normal.Z > 0.2 && FMath::Abs(Normal.Y) < 0.2);
		}

		Car->SetDriveFromHost(false);
		Car->BindHost(Host.Get());
		bCar &= TestTrue(*(Id + TEXT(" : voiture construite")), Car->BuildCar(*Session))
			&& TestEqual(*(Id + TEXT(" : balais construits")), Car->GetWiperCount(), Declared);
		const rg_frame_view* View = nullptr;
		auto Frame = [&]()
		{
			if (const rg_frame_view* Last = Host->TickHost(1.0f / 60.0f)) { Car->Present(*Last, 1.0f / 60.0f); View = Last; }
			FPlatformProcess::Sleep(1.0f / 120.0f);
		};
		if (bCar)
		{
			for (int32 i = 0; i < 40; ++i) Frame();
			const FQuat Rest = Car->GetWiperPose(0).GetRotation();
			for (int32 Press = 0; Press < 2; ++Press)   // arret -> intermittent -> lent
			{
				Host->NotifyKey(RG_KEY_H);
				for (int32 i = 0; i < 4; ++i) Frame();
			}
			float Low = TNumericLimits<float>::Max(), High = TNumericLimits<float>::Lowest();
			double Turned = 0.0;
			int32 Published = 0;
			for (const double Until = FPlatformTime::Seconds() + 2.0; FPlatformTime::Seconds() < Until;)
			{
				Frame();
				if (!View) continue;
				Published = FMath::Max(Published, View->wipers.blade_count);
				Low = FMath::Min(Low, View->wipers.drive_angles_rad.x);
				High = FMath::Max(High, View->wipers.drive_angles_rad.x);
				Turned = FMath::Max(Turned, Rest.AngularDistance(Car->GetWiperPose(0).GetRotation()));
			}
			const float Sweep = FMath::DegreesToRadians(FMath::Abs(Visual->wipers[0].sweep_angle_deg));
			AddInfo(FString::Printf(TEXT("%s : %d balai(s) publie(s), angle mene sur %.1f deg, noeud tourne de %.1f deg (course %.1f deg)"), *Id, Published,
				FMath::RadiansToDegrees(High - Low), FMath::RadiansToDegrees(Turned), FMath::RadiansToDegrees(Sweep)));
			bCar &= TestEqual(*(Id + TEXT(" : balais publies par l'hote")), Published, Declared);
			bCar &= TestTrue(*(Id + TEXT(" : angle mene sur la course")), High - Low > 0.8f * Sweep);
			bCar &= TestTrue(*(Id + TEXT(" : noeud du balai tourne")), Turned > 0.5 * Sweep);
		}
		bOk &= bCar;
		Car->Destroy();
		Host->DestroyHost();
	}
	return bOk;
}

#endif
