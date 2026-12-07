#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingCapture.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingCapturePoseTest, "RacingGame.Capture.Pose",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

bool FRacingCapturePoseTest::RunTest(const FString& Parameters)
{
	using namespace RacingCapture;
	// Cas de référence : gauche = (avant.Y, -avant.X). Offset 1 m, hauteur 0, regard droit devant.
	{
		FRoadPoint Here; Here.Forward = FVector(1, 0, 0);
		FRoadPoint Ahead; Ahead.Center = FVector(1000, 0, 0);
		const FPose P = ComputePose(Here, Ahead, 1.f, 0.f, 0.f);
		TestTrue(*FString::Printf(TEXT("avant (1,0,0) -> gauche (0,-1,0) : %s"), *P.Location.ToString()), P.Location.Equals(FVector(0, -100, 0), 1e-3));
	}
	{
		FRoadPoint Here; Here.Forward = FVector(0, 1, 0);
		FRoadPoint Ahead; Ahead.Center = FVector(0, 1000, 0);
		const FPose P = ComputePose(Here, Ahead, 1.f, 0.f, 0.f);
		TestTrue(*FString::Printf(TEXT("avant (0,1,0) -> gauche (1,0,0) : %s"), *P.Location.ToString()), P.Location.Equals(FVector(100, 0, 0), 1e-3));
	}
	// Offset 2, hauteur 1, centre devant à 4 000 cm (sur la même ligne latérale que l'oeil) : lacet 0.
	{
		FRoadPoint Here; Here.Center = FVector(500, 300, 50); Here.Forward = FVector(1, 0, 0);
		FRoadPoint Ahead; Ahead.Center = Here.Center + FVector(4000, -200, 0);
		const FPose P = ComputePose(Here, Ahead, 2.f, 1.f, 0.f);
		TestTrue(*FString::Printf(TEXT("oeil = centre + (0,-200,100) : %s"), *P.Location.ToString()), P.Location.Equals(Here.Center + FVector(0, -200, 100), 1e-3));
		TestTrue(*FString::Printf(TEXT("lacet 0 : %f"), P.Rotation.Yaw), FMath::Abs(P.Rotation.Yaw) < 0.2f);
	}
	// Selon la formule du contrat, un centre devant sur l'axe donne atan(200/4000) = 2,862 degres de lacet ; le pitch s'ajoute.
	{
		FRoadPoint Here; Here.Forward = FVector(1, 0, 0);
		FRoadPoint Ahead; Ahead.Center = FVector(4000, 0, 0);
		const FPose P = ComputePose(Here, Ahead, 2.f, 1.f, -35.f);
		TestTrue(*FString::Printf(TEXT("lacet vers l'axe : %f"), P.Rotation.Yaw), FMath::Abs(P.Rotation.Yaw - 2.862f) < 0.05f);
		TestTrue(*FString::Printf(TEXT("pitch : %f"), P.Rotation.Pitch), FMath::Abs(P.Rotation.Pitch + 35.f) < 0.05f);
	}
	return true;
}

#endif
