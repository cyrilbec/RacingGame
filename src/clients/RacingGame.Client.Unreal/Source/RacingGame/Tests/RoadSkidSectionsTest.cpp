#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "Engine/World.h"
#include "ProceduralMeshComponent.h"
#include "../RacingSkidMarks.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingRoadSkidSectionsTest, "RacingGame.Road.SkidSections",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

/** Les 16 sections naissent au chargement à pleine capacité ; l'envoi des traces, anneau bouclé compris, ne fait que les mettre à jour. */
bool FRacingRoadSkidSectionsTest::RunTest(const FString& Parameters)
{
	UWorld* World = UWorld::CreateWorld(EWorldType::Game, false);
	if (!TestNotNull(TEXT("monde"), World)) return false;
	ARacingSkidMarks* Marks = World->SpawnActor<ARacingSkidMarks>();
	if (!TestNotNull(TEXT("acteur"), Marks)) { World->DestroyWorld(false); return false; }
	Marks->Prepare(nullptr);
	UProceduralMeshComponent* Mesh = Marks->GetMesh();
	constexpr int32 Blocks = ARacingSkidMarks::BlockCount, Quads = ARacingSkidMarks::QuadsPerBlock;
	TestEqual(TEXT("sections creees au chargement"), Mesh->GetNumSections(), Blocks);
	TestEqual(TEXT("creations au chargement"), Marks->GetCreateCalls(), Blocks);
	for (int32 Block = 0; Block < Blocks; ++Block)
	{
		const FProcMeshSection* Section = Mesh->GetProcMeshSection(Block);
		if (!TestNotNull(TEXT("section"), Section)) continue;
		TestEqual(TEXT("sommets a pleine capacite"), Section->ProcVertexBuffer.Num(), Quads * 4);
		TestEqual(TEXT("indices a pleine capacite"), Section->ProcIndexBuffer.Num(), Quads * 6);
	}

	// Ruban d'un point par mètre, par lots : chaque lot est envoyé (Flush), l'anneau boucle une fois.
	auto Feed = [Marks](int32 First, int32 Last)
	{
		TArray<rg_skid_point> Points;
		for (int32 I = First; I < Last; ++I) Points.Add(rg_skid_point{ { I * 100.f, 0.f, 0.f }, { 0.f, 0.f, 1.f }, 30.f, 0.5f, 7u });
		Marks->Ingest(Points);
		Marks->Flush();
	};
	Feed(0, 40);
	TestEqual(TEXT("un envoi"), Marks->GetUpdateCalls(), 1);
	const FBox Box = Mesh->CalcBounds(FTransform::Identity).GetBox().ExpandBy(1.0);
	TestTrue(TEXT("premier quad dans les bornes"), Box.IsInside(FVector(0.0, -15.0, 1.0)));
	TestTrue(TEXT("dernier quad dans les bornes"), Box.IsInside(FVector(3900.0, 15.0, 1.0)));
	const int32 Points = Blocks * Quads + 12;   // le quad d'indice Blocks * Quads est le premier du bloc 0, réécrit
	for (int32 First = 40; First < Points; First += 1000) Feed(First, FMath::Min(First + 1000, Points));
	TestEqual(TEXT("aucune creation apres l'anneau boucle"), Marks->GetCreateCalls(), Blocks);
	TestEqual(TEXT("sections inchangees"), Mesh->GetNumSections(), Blocks);
	TestTrue(TEXT("envois par mise a jour"), Marks->GetUpdateCalls() > Blocks);
	const FProcMeshSection* Block0 = Mesh->GetProcMeshSection(0);
	if (TestNotNull(TEXT("bloc 0"), Block0))
	{
		TestEqual(TEXT("sommets inchanges"), Block0->ProcVertexBuffer.Num(), Quads * 4);
		TestTrue(TEXT("bloc 0 reecrit par le tour suivant"), Block0->ProcVertexBuffer[0].Position.Equals(FVector(Blocks * Quads * 100.0, -15.0, 1.0), 1e-3));
	}
	World->DestroyWorld(false);
	return true;
}

#endif
