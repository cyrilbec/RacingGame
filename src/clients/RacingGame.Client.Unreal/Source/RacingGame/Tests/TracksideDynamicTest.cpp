#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingTracksideMotion.h"
#include "../RacingTrackside.h"
#include "Components/HierarchicalInstancedStaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "Engine/World.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingTracksideDynamicTest, "RacingGame.Trackside.Dynamic",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

/** Clés replace lues (nœud GLB, rangs), visibilité racine et morceau selon les bits, instance HISM replace masquée par DetachSource. */
bool FRacingTracksideDynamicTest::RunTest(const FString& Parameters)
{
	ARacingTracksideMotion::FReplaceKey Key;
	TestTrue(TEXT("nœud replace"), ARacingTracksideMotion::ParseReplaceKey(TEXT("a.glb#replace#{\"node\":\"Cone_01\"}"), Key));
	TestEqual(TEXT("nœud"), Key.Node, FString(TEXT("Cone_01")));
	TestEqual(TEXT("fichier"), Key.File, FString(TEXT("a.glb")));
	TestTrue(TEXT("placements replace"), ARacingTracksideMotion::ParseReplaceKey(TEXT("trackside.json#replace#{\"indices\":[[4,2],[10,1]]}"), Key));
	TestEqual(TEXT("rangs"), Key.Ranks, TArray<int32>({ 4, 5, 10 }));
	TestFalse(TEXT("retain ignoré"), ARacingTracksideMotion::ParseReplaceKey(TEXT("a.glb#retain#{\"node\":\"x\"}"), Key));

	TestTrue(TEXT("racine active"), ARacingTracksideMotion::IsVisible(1, false, 0));
	TestFalse(TEXT("racine inactive"), ARacingTracksideMotion::IsVisible(0, false, 0));
	TestFalse(TEXT("racine cassée masquée"), ARacingTracksideMotion::IsVisible(1 | 4, false, 0));
	TestFalse(TEXT("morceau masqué avant la casse"), ARacingTracksideMotion::IsVisible(1, true, 1));
	TestTrue(TEXT("morceau visible au bit 2 du parent"), ARacingTracksideMotion::IsVisible(1, true, 1 | 4));

	UWorld* World = UWorld::CreateWorld(EWorldType::Game, false);
	if (!TestNotNull(TEXT("monde"), World)) return false;
	UStaticMesh* Cube = LoadObject<UStaticMesh>(nullptr, TEXT("/Engine/BasicShapes/Cube.Cube"));
	ARacingTrackside* Trackside = World->SpawnActor<ARacingTrackside>();
	if (TestNotNull(TEXT("acteur"), Trackside) && TestNotNull(TEXT("maillage"), Cube))
	{
		Trackside->AddAsset(TEXT("Trackside_test"), Cube, { FTransform(FVector(100.0, 0.0, 0.0)) }, { TEXT("trackside.json#4") });
		UStaticMesh* Found = nullptr;
		FTransform Placed;
		TestTrue(TEXT("instance replace détachée"), Trackside->DetachSource(TEXT("trackside.json#4"), Found, Placed));
		TestTrue(TEXT("position source"), Placed.GetLocation().Equals(FVector(100.0, 0.0, 0.0), 1e-3));
		TestFalse(TEXT("détachée une seule fois"), Trackside->DetachSource(TEXT("trackside.json#4"), Found, Placed));
	}
	World->DestroyWorld(false);
	return true;
}

#endif
