#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingCarSoftParts.h"
#include "../RacingCarTires.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingTiresKeychainTest, "RacingGame.Car.TiresKeychain",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

/** Repère de roue dans le maillage, pose de la peluche et de la ficelle au repos. */
bool FRacingTiresKeychainTest::RunTest(const FString& Parameters)
{
	// Maillage a l'echelle 2 (unites locales par cm du monde 0,5), tourne de 90 degres autour de Z : gauche (monde -Y) devient l'axe local +X ou -X.
	FVector Axle, Ahead, Below;
	double LocalPerMeter = 0.0;
	const FTransform Mesh(FRotator(0.0, 90.0, 0.0), FVector(100.0, 0.0, 0.0), FVector(2.0));
	TestTrue(TEXT("echelle uniforme"), FRacingCarTires::WheelFrameInMesh(Mesh, FVector(0, -1, 0), FVector(1, 0, 0), FVector(0, 0, -1), Axle, Ahead, Below, LocalPerMeter));
	TestNearlyEqual(TEXT("unites locales par metre"), static_cast<float>(LocalPerMeter), 50.f, 1e-3f);
	TestTrue(TEXT("axe unitaire"), FMath::IsNearlyEqual(static_cast<float>(Axle.Size()), 1.f, 1e-5f));
	TestTrue(TEXT("bas en -Z local"), Below.Equals(FVector(0, 0, -1), 1e-5));
	TestFalse(TEXT("echelle non uniforme"), FRacingCarTires::WheelFrameInMesh(FTransform(FQuat::Identity, FVector::ZeroVector, FVector(1.0, 1.0, 1.1)),
		FVector(0, -1, 0), FVector(1, 0, 0), FVector(0, 0, -1), Axle, Ahead, Below, LocalPerMeter));

	// Peluche au repos : suspendue verticalement a 9 cm sous le pivot, ficelle tendue (mou nul), a 100 cm du modele par metre.
	rg_keychain_view View = {};
	View.position_meters = rg_vec3{ 0.f, -0.09f, 0.f };
	View.length_meters = 0.09f;
	View.direction = rg_vec3{ 0.f, -1.f, 0.f };
	View.axis_x = rg_vec3{ 1.f, 0.f, 0.f };
	View.loop_distance_meters = 0.09f;
	FRacingCarKeychain::FPose Pose;
	FRacingCarKeychain::Compute(View, 100.0, Pose);
	TestTrue(TEXT("peluche 9 cm sous le pivot"), Pose.Plush.GetLocation().Equals(FVector(0.0, 0.0, -9.0), 1e-3));
	TestTrue(TEXT("sa boucle vers le haut"), Pose.Plush.TransformVectorNoScale(FVector::UpVector).Equals(FVector::UpVector, 1e-4));
	TestTrue(TEXT("sans ecrasement"), Pose.Plush.GetScale3D().Equals(FVector::OneVector, 1e-5));
	for (int32 i = 0; i < FRacingCarKeychain::StringSegments; ++i) TestTrue(FString::Printf(TEXT("segment %d"), i), Pose.bSegment[i]);
	TestTrue(TEXT("dernier segment au bout de la ficelle"),
		Pose.Segment[5].GetLocation().Equals(FVector(0.0, 0.0, -8.25), 1e-3));
	TestNearlyEqual(TEXT("longueur d'un segment"), static_cast<float>(Pose.Segment[0].GetScale3D().Z * 100.0), 1.5f, 1e-3f);
	// Ecrasement : 0,5 -> 1,2 en travers, 0,5 en hauteur.
	View.squash = 0.5f;
	FRacingCarKeychain::Compute(View, 100.0, Pose);
	TestTrue(TEXT("ecrasement"), Pose.Plush.GetScale3D().Equals(FVector(1.2, 1.2, 0.5), 1e-5));
	return true;
}

#endif
