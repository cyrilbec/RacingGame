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
	/** Hote de vérification : démarré, détruit à la sortie. */
	struct FVerificationHost
	{
		FScopedHostSettings Scoped{TEXT("porsche_992_gt3_cup"), TEXT("imola_2024")};
		TStrongObjectPtr<UGameInstance> Instance{NewObject<UGameInstance>(GEngine)};
		TStrongObjectPtr<URacingHostSubsystem> Host{NewObject<URacingHostSubsystem>(Instance.Get())};
		bool bStarted = false;

		bool Start()
		{
			bStarted = Host->CreateHost(nullptr, false) && Host->StartHost();
			return bStarted;
		}

		const rg_frame_view* Tick(int32 Count)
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

	void RubberProfile(float Offset, float* Rubber, float* Marbles, float* Debris, void*)
	{
		const float Edge = FMath::Abs(Offset) < 1.5f ? 1.f : 0.f;
		*Rubber = 0.6f * Edge;
		*Marbles = 0.3f * (1.f - Edge);
		*Debris = 0.5f * (1.f - Edge);
	}
}

#define RG_VERIF_TEST(Class, Name) \
	IMPLEMENT_SIMPLE_AUTOMATION_TEST(Class, "RacingGame.Verification." Name, \
		EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

RG_VERIF_TEST(FVerifRainOverrideTest, "Presentation.Rain")
bool FVerifRainOverrideTest::RunTest(const FString&)
{
	FVerificationHost H;
	if (!TestTrue(TEXT("hote demarre"), H.Start())) return false;
	const rg_frame_view* View = H.Tick(10);
	if (!TestNotNull(TEXT("vue"), View)) return false;
	if (!TestTrue(TEXT("pluie imposee"), H.Host->SetRainOverride(1.f))) return false;
	View = H.Tick(10);
	if (!TestNotNull(TEXT("vue imposee"), View)) return false;
	TestTrue(TEXT("pluie imposee a 1"), View->weather.rain01 > 0.99f);
	TestTrue(TEXT("pluie rendue a la meteo"), H.Host->SetRainOverride(-1.f));
	View = H.Tick(10);
	if (!TestNotNull(TEXT("vue rendue"), View)) return false;
	TestTrue(TEXT("pluie suit la meteo"), View->weather.rain01 < 0.99f);
	return true;
}

RG_VERIF_TEST(FVerifRubberFixtureTest, "Presentation.Rubber")
bool FVerifRubberFixtureTest::RunTest(const FString&)
{
	FVerificationHost H;
	if (!TestTrue(TEXT("hote demarre"), H.Start())) return false;
	H.Tick(5);
	rg_rubber_fixture Fixture = {};
	if (!TestTrue(TEXT("gomme peinte"), H.Host->PaintRubberFixture(&RubberProfile, nullptr, Fixture))) return false;
	TestTrue(TEXT("texture non vide"), Fixture.width > 0 && Fixture.height > 0 && Fixture.pixel_bytes > 0 && Fixture.pixels != nullptr);
	TestTrue(TEXT("debris presents"), Fixture.has_debris != 0);
	return true;
}

RG_VERIF_TEST(FVerifWaterFixtureTest, "Presentation.Water")
bool FVerifWaterFixtureTest::RunTest(const FString&)
{
	FVerificationHost H;
	if (!TestTrue(TEXT("hote demarre"), H.Start())) return false;
	H.Tick(5);
	H.Host->SetRainOverride(1.f);
	H.Tick(10);
	rg_water_fixture Fixture = {};
	if (!TestTrue(TEXT("eau publiee"), H.Host->PublishWaterFixture(Fixture))) return false;
	TestTrue(TEXT("texture non vide"), Fixture.width > 0 && Fixture.height > 0 && Fixture.pixels != nullptr);
	TestTrue(TEXT("profondeur hors piste > 0"), Fixture.off_road_depth_m > 0.f);
	return true;
}

RG_VERIF_TEST(FVerifTireShapeTest, "Presentation.TireShape")
bool FVerifTireShapeTest::RunTest(const FString&)
{
	FVerificationHost H;
	if (!TestTrue(TEXT("hote demarre"), H.Start())) return false;
	H.Tick(5);
	rg_tire_shape_view Rest = {};
	rg_tire_shape_view Loaded = {};
	if (!TestTrue(TEXT("repos"), H.Host->ForceTireShape(0, 0.f, 0.f, 0.f, 0.f, Rest))) return false;
	if (!TestTrue(TEXT("deforme"), H.Host->ForceTireShape(0, 0.02f, 0.01f, 0.01f, 0.05f, Loaded))) return false;
	TestTrue(TEXT("forme deformee"), Loaded.radial > Rest.radial && Loaded.radial > 0.f);
	rg_tire_shape_view Back = {};
	if (!TestTrue(TEXT("retour au repos"), H.Host->ForceTireShape(0, 0.f, 0.f, 0.f, 0.f, Back))) return false;
	TestTrue(TEXT("forme revenue au repos"), FMath::IsNearlyEqual(Back.radial, Rest.radial, 1e-4f));
	return true;
}

RG_VERIF_TEST(FVerifSoftPartsTest, "Presentation.SoftParts")
bool FVerifSoftPartsTest::RunTest(const FString&)
{
	FVerificationHost H;
	if (!TestTrue(TEXT("hote demarre"), H.Start())) return false;
	H.Tick(5);
	rg_soft_parts_view Out = {};
	if (!TestTrue(TEXT("corps stabilise"), H.Host->SettleSoftParts(FVector3f(0.f, 0.f, 10.f), 2.f, Out))) return false;
	const float Head = Out.driver.head_offset_meters.x + Out.driver.head_offset_meters.y + Out.driver.head_offset_meters.z;
	TestTrue(TEXT("tete finie"), FMath::IsFinite(Head));
	TestTrue(TEXT("filet fini"), FMath::IsFinite(Out.window_net.ripple_meters));
	return true;
}

RG_VERIF_TEST(FVerifRehearsalTest, "Presentation.Rehearsal")
bool FVerifRehearsalTest::RunTest(const FString&)
{
	FVerificationHost H;
	if (!TestTrue(TEXT("hote demarre"), H.Start())) return false;
	H.Tick(5);
	rg_dashboard_rehearsal Dash = {};
	Dash.struct_size = sizeof(rg_dashboard_rehearsal);
	Dash.page = 0;
	Dash.time_seconds = 60.0;
	Dash.active = 1;
	rg_dashboard_screen_view Screen = {};
	if (!TestTrue(TEXT("tableau de bord repete"), H.Host->RehearseDashboard(Dash, Screen))) return false;
	TestTrue(TEXT("tableau de bord non vide"), Screen.page_count > 0);
	Dash.active = 0;
	rg_dashboard_screen_view Released = {};
	H.Host->RehearseDashboard(Dash, Released);

	rg_wiper_rehearsal Wipe = {};
	Wipe.struct_size = sizeof(rg_wiper_rehearsal);
	Wipe.active = 1;
	Wipe.restart = 1;
	Wipe.sweep_first = 1;
	Wipe.mode = 2;
	Wipe.step_seconds = 0.01f;
	Wipe.steps = 100;
	Wipe.rain_rate_mm_per_h = 20.f;
	rg_wiper_rehearsal_view Blades = {};
	if (!TestTrue(TEXT("essuie-glaces repetes"), H.Host->RehearseWipers(Wipe, Blades))) return false;
	TestTrue(TEXT("essuie-glaces non vides"), Blades.view.blade_count > 0);
	Wipe.active = 0;
	rg_wiper_rehearsal_view Freed = {};
	H.Host->RehearseWipers(Wipe, Freed);
	return true;
}

RG_VERIF_TEST(FVerifFreeCameraTest, "Presentation.FreeCamera")
bool FVerifFreeCameraTest::RunTest(const FString&)
{
	FVerificationHost H;
	if (!TestTrue(TEXT("hote demarre"), H.Start())) return false;
	const rg_frame_view* View = H.Tick(10);
	if (!TestNotNull(TEXT("vue"), View)) return false;
	const float Pos[3] = {View->camera.pose.position.x, View->camera.pose.position.y, View->camera.pose.position.z};
	const float Rot[4] = {0.f, 0.f, 0.f, 1.f};
	rg_camera_view Cam = {};
	if (!TestTrue(TEXT("camera libre presentee"), H.Host->PresentFree(Pos, Rot, 1.0 / 60.0, Cam))) return false;
	TestTrue(TEXT("pose finie"), FMath::IsFinite(Cam.pose.position.x) && FMath::IsFinite(Cam.pose.position.y)
		&& FMath::IsFinite(Cam.pose.position.z) && FMath::IsFinite(Cam.pose.rotation.w));
	float Height = 0.f;
	if (!TestTrue(TEXT("altitude du sol"), H.Host->GroundHeight(Pos, Height))) return false;
	TestTrue(TEXT("altitude finie"), FMath::IsFinite(Height));
	return true;
}

#undef RG_VERIF_TEST

#endif
