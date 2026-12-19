#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "Components/InstancedStaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "Engine/World.h"
#include "Materials/MaterialInterface.h"
#include "../RacingGrass.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingRenderGrassPoolTest, "RacingGame.Render.GrassPool",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

/** Réserve remplie au chargement : prendre autant de composants que la réserve n'en crée aucun ; le suivant passe par le filet et se compte. */
bool FRacingRenderGrassPoolTest::RunTest(const FString& Parameters)
{
	UWorld* World = UWorld::CreateWorld(EWorldType::Game, false);
	if (!TestNotNull(TEXT("monde"), World)) return false;
	UStaticMesh* Cube = LoadObject<UStaticMesh>(nullptr, TEXT("/Engine/BasicShapes/Cube.Cube"));
	UMaterialInterface* Material = LoadObject<UMaterialInterface>(nullptr, TEXT("/Engine/EngineMaterials/WorldGridMaterial.WorldGridMaterial"));
	ARacingGrass* Grass = World->SpawnActor<ARacingGrass>();
	if (TestNotNull(TEXT("acteur"), Grass) && TestNotNull(TEXT("maillage"), Cube) && TestNotNull(TEXT("materiau"), Material))
	{
		constexpr int32 PointsPerSide = 8, Bands = 4, Surfaces = 2;
		TArray<int32> Order;
		for (int32 I = 0; I < PointsPerSide * PointsPerSide; ++I) Order.Add(I);
		Grass->SetTuft(Cube);
		Grass->SetLayout(12.f, {});
		Grass->SetPlacement(6.f, 6.f, 3.f, PointsPerSide, 0.5f, Order);
		// Deux matériaux sur le même sol plat de 600 m : tous les pavés en portent deux.
		const TArray<FVector> Corners = { FVector(0, 0, 0), FVector(60000, 0, 0), FVector(0, 60000, 0), FVector(60000, 0, 0), FVector(60000, 60000, 0), FVector(0, 60000, 0) };
		const TArray<FVector2D> Uvs = { FVector2D(0, 0), FVector2D(1, 0), FVector2D(0, 1), FVector2D(1, 0), FVector2D(1, 1), FVector2D(0, 1) };
		for (int32 S = 0; S < Surfaces; ++S) TestEqual(TEXT("triangles gardes"), Grass->AddSurface(Material, Corners, Uvs), 2);
		Grass->Prepare();

		// Rayon 12 m + marge 6 m = 3 pavés : entre l'aire du disque et un carré de 8 x 8 pavés.
		const int32 Target = Grass->GetPoolTarget();
		TestTrue(TEXT("reserve dimensionnee"), Target >= 28 * Surfaces * Bands && Target <= 64 * Surfaces * Bands);
		TestEqual(TEXT("multiple de materiaux x tranches"), Target % (Surfaces * Bands), 0);
		TestEqual(TEXT("reserve remplie au chargement"), Grass->GetPoolSize(), Target);
		for (int32 I = 0; I < Target; ++I) TestNotNull(TEXT("composant de la reserve"), Grass->Take());
		TestEqual(TEXT("reserve vidée"), Grass->GetPoolSize(), 0);
		TestEqual(TEXT("aucune creation en course"), Grass->GetRuntimeCreations(), 0);
		TestNotNull(TEXT("filet"), Grass->Take());
		TestEqual(TEXT("creation du filet comptee"), Grass->GetRuntimeCreations(), 1);
	}
	World->DestroyWorld(false);
	return true;
}

#endif
