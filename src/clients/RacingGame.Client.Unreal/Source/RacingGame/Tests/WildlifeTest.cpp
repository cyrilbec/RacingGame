#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingWildlife.h"
#include "Engine/StaticMesh.h"
#include "Engine/World.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingWildlifeTest, "RacingGame.Wildlife.Groups",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

namespace
{
	rg_bird MakeBird(int32 Species, int32 Mesh, int32 Lod, float X)
	{
		rg_bird Bird = {};
		Bird.position = { X, 0.f, 0.f };
		Bird.orientation = { 0.f, 0.f, 0.f, 1.f };
		Bird.scale = 1.f;
		Bird.species = static_cast<uint8>(Species);
		Bird.mesh = static_cast<uint8>(Mesh);
		Bird.lod = static_cast<uint8>(Lod);
		return Bird;
	}
}

/** Sans espece aucun composant ; avec une espece, un composant par maillage fourni, instances ajustees au nombre d'oiseaux de l'image. */
bool FRacingWildlifeTest::RunTest(const FString& Parameters)
{
	UWorld* World = UWorld::CreateWorld(EWorldType::Game, false);
	if (!TestNotNull(TEXT("monde"), World)) return false;
	ARacingWildlife* Wildlife = World->SpawnActor<ARacingWildlife>();
	if (TestNotNull(TEXT("acteur"), Wildlife))
	{
		TestEqual(TEXT("aucun composant sans espece"), Wildlife->GroupCount(), 0);
		const rg_bird Lone[1] = { MakeBird(0, 0, 0, 0.f) };
		Wildlife->ApplyBirds(Lone);
		TestEqual(TEXT("oiseau sans espece ignore"), Wildlife->VisibleInstances(0, 0, 0), 0);

		UStaticMesh* Cube = LoadObject<UStaticMesh>(nullptr, TEXT("/Engine/BasicShapes/Cube.Cube"));
		if (TestNotNull(TEXT("maillage de test"), Cube))
		{
			TestEqual(TEXT("deux composants crees"), Wildlife->AddSpecies(0, Cube, nullptr, Cube, nullptr), 2);
			TestEqual(TEXT("deux composants"), Wildlife->GroupCount(), 2);
			const rg_bird Flock[5] = { MakeBird(0, 0, 0, 0.f), MakeBird(0, 0, 0, 100.f), MakeBird(0, 1, 0, 200.f), MakeBird(0, 0, 1, 300.f), MakeBird(3, 0, 0, 400.f) };
			Wildlife->ApplyBirds(Flock);
			TestEqual(TEXT("pose niveau 0"), Wildlife->VisibleInstances(0, 0, 0), 2);
			TestEqual(TEXT("vol niveau 0"), Wildlife->VisibleInstances(0, 1, 0), 1);
			TestEqual(TEXT("niveau 1 sans modele ignore"), Wildlife->VisibleInstances(0, 0, 1), 0);
			TestEqual(TEXT("espece inconnue ignoree"), Wildlife->VisibleInstances(3, 0, 0), 0);
			Wildlife->ApplyBirds(MakeArrayView(Flock, 1));
			TestEqual(TEXT("une seule pose"), Wildlife->VisibleInstances(0, 0, 0), 1);
			TestEqual(TEXT("plus de vol"), Wildlife->VisibleInstances(0, 1, 0), 0);
			Wildlife->ApplyBirds(TConstArrayView<rg_bird>());
			TestEqual(TEXT("image vide"), Wildlife->VisibleInstances(0, 0, 0), 0);
		}
		const FTransform Placed = ARacingWildlife::InstanceTransform(MakeBird(0, 0, 0, 250.f));
		TestTrue(TEXT("position du moteur"), Placed.GetLocation().Equals(FVector(250.0, 0.0, 0.0), 1e-4));
		TestTrue(TEXT("bec vers +X apres correction"), Placed.GetRotation().RotateVector(FVector(0.0, -1.0, 0.0)).Equals(FVector(1.0, 0.0, 0.0), 1e-4));
		TestTrue(TEXT("envergure selon Y apres correction"), Placed.GetRotation().RotateVector(FVector(1.0, 0.0, 0.0)).Equals(FVector(0.0, 1.0, 0.0), 1e-4));
	}
	World->DestroyWorld(false);
	return true;
}

#endif
