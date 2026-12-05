#include "Misc/AutomationTest.h"
#include "../RacingHostSubsystem.h"
#include "../RacingReplayCameras.h"
#include "HostTestSettings.h"
#include "UObject/StrongObjectPtr.h"
#include "Engine/Engine.h"
#include "Engine/GameInstance.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingReplayCamerasTest, "RacingGame.Replay.Cameras",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

bool FRacingReplayCamerasTest::RunTest(const FString& Parameters)
{
	using namespace RacingReplayCameras;
	// Plan par défaut : TV 8 s, poursuite 6 s, embarquée 6 s, en boucle.
	{
		const TArray<FCut> None;
		const TPair<double, EKind> Cases[] = { { 0.0, EKind::Tv }, { 7.99, EKind::Tv }, { 8.0, EKind::Chase }, { 13.99, EKind::Chase },
			{ 14.0, EKind::Onboard }, { 19.99, EKind::Onboard }, { 20.0, EKind::Tv }, { 28.0, EKind::Chase } };
		for (const auto& Case : Cases)
			TestEqual(*FString::Printf(TEXT("plan par defaut a %.2f s"), Case.Key), static_cast<int32>(CameraAt(None, Case.Key)), static_cast<int32>(Case.Value));
		const TArray<FCut> Plan = { { 2.0, EKind::Chase }, { 5.0, EKind::Onboard } };
		TestEqual(TEXT("avant la premiere coupe"), static_cast<int32>(CameraAt(Plan, 0.0)), static_cast<int32>(EKind::Chase));
		TestEqual(TEXT("seconde coupe"), static_cast<int32>(CameraAt(Plan, 5.0)), static_cast<int32>(EKind::Onboard));
		TestEqual(TEXT("derniere coupe tenue"), static_cast<int32>(CameraAt(Plan, 500.0)), static_cast<int32>(EKind::Onboard));
	}
	// Poursuite : voiture à l'origine vers +X -> œil (-600, 0, 180), visée (200, 0, 0) : piqué atan(180/800) = 12,680 deg.
	{
		const RacingCapture::FPose P = ChasePose(FVector::ZeroVector, FVector::ForwardVector);
		TestTrue(*FString::Printf(TEXT("oeil de poursuite : %s"), *P.Location.ToString()), P.Location.Equals(FVector(-600, 0, 180), 1e-3));
		TestTrue(*FString::Printf(TEXT("pique : %f"), P.Rotation.Pitch), FMath::Abs(P.Rotation.Pitch + 12.680) < 0.01);
		// Lissage critique, échelon de 90 deg : reste 3 e^-2 de l'écart après 0,3 s, quel que soit le découpage.
		for (const int32 Steps : { 1, 18 })
		{
			FChaseState State;
			StepChase(State, 0.0, 0.0);
			for (int32 i = 0; i < Steps; ++i) StepChase(State, UE_DOUBLE_HALF_PI, 0.3 / Steps);
			TestTrue(*FString::Printf(TEXT("cap apres 0,3 s en %d pas : %f"), Steps, FMath::RadiansToDegrees(State.YawRad)),
				FMath::Abs(FMath::RadiansToDegrees(State.YawRad) - 53.459) < 0.01);
		}
		FChaseState Wrap;
		StepChase(Wrap, FMath::DegreesToRadians(179.0), 0.0);
		StepChase(Wrap, FMath::DegreesToRadians(-179.0), 0.05);
		TestTrue(TEXT("passage par 180 deg au plus court"), FMath::Abs(FMath::RadiansToDegrees(Wrap.YawRad)) > 179.0);
		StepChase(Wrap, 0.0, -1.0);
		TestTrue(TEXT("retour en arriere du rejeu : cap pose sans lissage"), Wrap.YawRad == 0.0);
	}
	// Côté du poste : virage à droite -> à gauche, virage à gauche -> à droite, ligne droite -> à gauche (avant +X : gauche = -Y).
	{
		RacingCapture::FRoadPoint Here;
		TestTrue(TEXT("virage a droite"), TvPostLocation(Here, FVector(1, 0, 0), FVector(1, 0.05, 0).GetSafeNormal()).Equals(FVector(0, -1800, 500), 1e-3));
		TestTrue(TEXT("virage a gauche"), TvPostLocation(Here, FVector(1, 0, 0), FVector(1, -0.05, 0).GetSafeNormal()).Equals(FVector(0, 1800, 500), 1e-3));
		TestTrue(TEXT("ligne droite"), TvPostLocation(Here, FVector(1, 0, 0), FVector(1, 0, 0)).Equals(FVector(0, -1800, 500), 1e-3));
	}
	// Poste actif : le plus proche devant ; en boucle, le poste 0 suit le dernier.
	{
		TestEqual(TEXT("au poste 0"), ActiveTvPost(0.f, 20, 4905.36f), 0);
		TestEqual(TEXT("a 100 m"), ActiveTvPost(100.f, 20, 4905.36f), 1);
		TestEqual(TEXT("a 4800 m en boucle"), ActiveTvPost(4800.f, 20, 4905.36f), 0);
		TestEqual(TEXT("a 4920 m en boucle"), ActiveTvPost(4920.f, 20, 4905.36f), 1);
		TestEqual(TEXT("a 4800 m sans boucle"), ActiveTvPost(4800.f, 20, 0.f), 19);
		TestEqual(TEXT("aucun poste"), ActiveTvPost(0.f, 0, 0.f), -1);
	}
	// Champ : voiture de 1,30 m à 18,75 m -> 2 atan(130 / (0,3 x 1875)) = 26,027 deg.
	TestTrue(*FString::Printf(TEXT("champ TV : %f"), TvFovVerticalDeg(1875.0, 130.0)), FMath::Abs(TvFovVerticalDeg(1875.0, 130.0) - 26.027f) < 0.01f);
	{
		const TArray<FVector> Samples = { FVector(0, 0, 0), FVector(200, 0, 0), FVector(400, 0, 0) };
		TestEqual(TEXT("station la plus proche"), NearestStation(Samples, 2.f, FVector(260, 90, 0)), 2.f);
	}

	// Postes d'Imola aux stations 0 et 250 m. Valeurs écrites à partir de rg_host_road_frame (relevé) et des formules :
	// s=0   : centre (38700,0000 ; 25694,3672 ; -1443,9830), avant (0 ; -1) ; caps à 0 et 10 m : virage à droite -> gauche (-1 ; 0).
	// s=250 : centre (41396,7695 ; 1020,5367 ; -1307,2661), avant (0,1880540 ; -0,9821588) ; caps à 240 et 260 m : virage à droite.
	const FScopedHostSettings Scoped(TEXT("porsche_992_gt3_cup"), TEXT("imola_2024"));
	TStrongObjectPtr<UGameInstance> Instance(NewObject<UGameInstance>(GEngine));
	TStrongObjectPtr<URacingHostSubsystem> Host(NewObject<URacingHostSubsystem>(Instance.Get()));
	if (!TestTrue(TEXT("hote cree"), Host->CreateHost(nullptr, false))) return false;
	Host->SetKeyboardEnabled(false);
	if (!TestTrue(TEXT("hote demarre"), Host->StartHost())) { Host->DestroyHost(); return false; }
	const TPair<float, FVector> Expected[] = { { 0.f, FVector(36900.0, 25694.3672, -943.983) }, { 250.f, FVector(39628.884, 682.040, -807.266) } };
	for (const auto& Case : Expected)
	{
		RacingCapture::FRoadPoint Here;
		FVector Before, After, Unused;
		if (!TestTrue(TEXT("repere de route"), Host->RoadFrame(Case.Key, Here.Center, Here.Forward)
			&& Host->RoadFrame(Case.Key - TvCurvatureProbeM, Unused, Before) && Host->RoadFrame(Case.Key + TvCurvatureProbeM, Unused, After))) continue;
		const FVector Post = TvPostLocation(Here, Before, After);
		TestTrue(*FString::Printf(TEXT("poste TV a %.0f m : %s (attendu %s)"), Case.Key, *Post.ToString(), *Case.Value.ToString()), Post.Equals(Case.Value, 0.1));
	}
	Host->DestroyHost();
	return true;
}

#endif
