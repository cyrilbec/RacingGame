#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingHostSubsystem.h"
#include "HostTestSettings.h"
#include "UObject/StrongObjectPtr.h"
#include "Engine/Engine.h"
#include "Engine/GameInstance.h"

#if WITH_DEV_AUTOMATION_TESTS

namespace
{
	/** Hôte démarré avec périphériques simulés ; détruit à la sortie de portée. */
	struct FVerificationHost
	{
		TStrongObjectPtr<UGameInstance> Instance;
		TStrongObjectPtr<URacingHostSubsystem> Host;
		bool bStarted = false;

		bool Start()
		{
			Instance.Reset(NewObject<UGameInstance>(GEngine));
			Host.Reset(NewObject<URacingHostSubsystem>(Instance.Get()));
			Host->bSimulatedControls = true;
			bStarted = Host->CreateHost(nullptr, false) && Host->StartHost();
			return bStarted;
		}

		/** Avance l'hôte en temps réel (la physique tourne sur son thread) ; rend la dernière vue. */
		const rg_frame_view* Frames(int32 Count)
		{
			const rg_frame_view* View = nullptr;
			for (int32 i = 0; i < Count; ++i)
			{
				View = Host->TickHost(1.0f / 120.0f);
				FPlatformProcess::Sleep(1.0f / 120.0f);
			}
			return View;
		}

		~FVerificationHost()
		{
			if (Host.IsValid()) Host->DestroyHost();
		}
	};
}

// Cockpit : action inconnue refusée avec un message, TC et répartition de freinage bornés (un refus rendu en butée ou si non réglable).
IMPLEMENT_SIMPLE_AUTOMATION_TEST(FVerificationCockpitTest, "RacingGame.Verification.Cockpit",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

bool FVerificationCockpitTest::RunTest(const FString& Parameters)
{
	const FScopedHostSettings Scoped(TEXT("porsche_992_gt3_cup"), TEXT("imola_2024"));
	FVerificationHost Fixture;
	if (!TestTrue(TEXT("hote demarre"), Fixture.Start())) return false;
	Fixture.Frames(10);

	TestTrue(TEXT("action inconnue : message d'erreur rendu"), !Fixture.Host->AdjustCockpit(TEXT("ActionInconnue")).IsEmpty());

	FString Last;
	for (int32 i = 0; i < 30; ++i) Last = Fixture.Host->AdjustCockpit(TEXT("TcIncrease"));
	TestTrue(TEXT("TC + repete : refus rendu en butee ou antipatinage non reglable"), !Last.IsEmpty());
	for (int32 i = 0; i < 30; ++i) Last = Fixture.Host->AdjustCockpit(TEXT("BrakeBiasRearward"));
	TestTrue(TEXT("repartition vers l'arriere repetee : refus rendu en butee"), !Last.IsEmpty());
	// Une action acceptee rend une chaine vide : un pas vers l'avant apres la butee arriere est accepte.
	TestTrue(TEXT("repartition vers l'avant acceptee apres la butee arriere"), Fixture.Host->AdjustCockpit(TEXT("BrakeBiasForward")).IsEmpty());
	return true;
}

// Siège : avant puis haut décalent la caméra intérieure, SeatReset ramène à l'œil du pilote ; duplication du profil actif sans erreur.
IMPLEMENT_SIMPLE_AUTOMATION_TEST(FVerificationSeatTest, "RacingGame.Verification.Seat",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

bool FVerificationSeatTest::RunTest(const FString& Parameters)
{
	const FScopedHostSettings Scoped(TEXT("porsche_992_gt3_cup"), TEXT("imola_2024"));
	FVerificationHost Fixture;
	if (!TestTrue(TEXT("hote demarre"), Fixture.Start())) return false;
	const rg_frame_view* View = Fixture.Frames(10);
	if (!TestNotNull(TEXT("vue"), View)) return false;
	TestTrue(TEXT("siege au repos"), FMath::Abs(View->camera.seat_forward_meters) < 0.0005f && FMath::Abs(View->camera.seat_up_meters) < 0.0005f);

	TestTrue(TEXT("SeatForward accepte"), Fixture.Host->AdjustSeat(TEXT("SeatForward")));
	View = Fixture.Frames(10);
	if (!TestNotNull(TEXT("vue apres SeatForward"), View)) return false;
	TestTrue(TEXT("SeatForward : 1 cm"), FMath::Abs(FMath::Abs(View->camera.seat_forward_meters) - 0.01f) < 0.003f);

	TestTrue(TEXT("SeatUp accepte"), Fixture.Host->AdjustSeat(TEXT("SeatUp")));
	View = Fixture.Frames(10);
	if (!TestNotNull(TEXT("vue apres SeatUp"), View)) return false;
	TestTrue(TEXT("SeatUp : 0,5 cm"), FMath::Abs(FMath::Abs(View->camera.seat_up_meters) - 0.005f) < 0.003f);

	const FString Error = Fixture.Host->DuplicateProfile(TEXT("Autre profil"));
	TestTrue(TEXT("duplication du profil actif sans erreur"), Error.IsEmpty());
	View = Fixture.Frames(10);
	if (!TestNotNull(TEXT("vue apres duplication"), View)) return false;
	TestTrue(TEXT("changer de profil ne deplace pas le siege"), FMath::Abs(FMath::Abs(View->camera.seat_forward_meters) - 0.01f) < 0.003f);

	TestTrue(TEXT("SeatReset accepte"), Fixture.Host->AdjustSeat(TEXT("SeatReset")));
	View = Fixture.Frames(10);
	if (!TestNotNull(TEXT("vue apres SeatReset"), View)) return false;
	TestTrue(TEXT("retour a l'oeil du pilote"), FMath::Abs(View->camera.seat_forward_meters) < 0.0005f && FMath::Abs(View->camera.seat_up_meters) < 0.0005f);
	return true;
}

// Périphériques simulés : branchés, axes et boutons pilotables, commandes vues dans le bloc des entrées.
IMPLEMENT_SIMPLE_AUTOMATION_TEST(FVerificationSimulatedControlsTest, "RacingGame.Verification.SimulatedControls",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

bool FVerificationSimulatedControlsTest::RunTest(const FString& Parameters)
{
	const FScopedHostSettings Scoped(TEXT("porsche_992_gt3_cup"), TEXT("imola_2024"));
	FVerificationHost Fixture;
	if (!TestTrue(TEXT("hote demarre"), Fixture.Start())) return false;
	Fixture.Frames(10);

	TestTrue(TEXT("pedalier debranche"), Fixture.Host->SetSimulatedConnected(TEXT("pedals"), false));
	TestTrue(TEXT("pedalier rebranche"), Fixture.Host->SetSimulatedConnected(TEXT("pedals"), true));
	TestTrue(TEXT("axe de direction"), Fixture.Host->SetSimulatedAxis(TEXT("base"), 0, 32767.f));
	TestTrue(TEXT("axe d'accelerateur"), Fixture.Host->SetSimulatedAxis(TEXT("pedals"), 0, 65535.f));
	TestTrue(TEXT("bouton de palette"), Fixture.Host->SetSimulatedButton(TEXT("rim"), 0, true));
	TestFalse(TEXT("fixture inconnue refusee"), Fixture.Host->SetSimulatedAxis(TEXT("inconnue"), 0, 0.f));

	const rg_frame_view* View = Fixture.Frames(30);
	if (!TestNotNull(TEXT("vue"), View)) return false;
	const rg_inputs_view& In = View->inputs;
	TestTrue(TEXT("direction vue dans les entrees"), FMath::Abs(In.steering01) > 0.1f || FMath::Abs(In.steering_wheel_radians) > 0.01f);
	TestTrue(TEXT("accelerateur vu dans les entrees"), In.throttle01 > 0.1f);
	return true;
}

#endif
