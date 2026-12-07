#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingRoadMesh.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingRoadChunksTest, "RacingGame.Road.Chunks",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

bool FRacingRoadChunksTest::RunTest(const FString& Parameters)
{
	auto Build = [](const TArray<float>& Stations, const TArray<int32>& Indices)
	{
		TArray<rg_vec3> Positions, Normals;
		TArray<rg_vec2> Uvs;
		for (int32 I = 0; I < Stations.Num(); ++I)
		{
			Positions.Add({ static_cast<float>(I), 0.f, 0.f });
			Normals.Add({ 0.f, 0.f, 1.f });
			Uvs.Add({ Stations[I], I % 2 == 0 ? -1.f : 1.f });
		}
		return RacingRoad::BuildChunks(Positions.GetData(), Normals.GetData(), Uvs.GetData(), Positions.Num(), Indices.GetData(), Indices.Num());
	};
	auto CheckStations = [this](const TCHAR* What, const FRacingRoadChunk& Chunk, const TArray<float>& Expected)
	{
		if (!TestEqual(FString::Printf(TEXT("%s : sommets"), What), Chunk.Uvs.Num(), Expected.Num())) return;
		for (int32 I = 0; I < Expected.Num(); ++I)
		{
			TestEqual(FString::Printf(TEXT("%s : UV x %d"), What, I), static_cast<float>(Chunk.Uvs[I].X), Expected[I], 1e-4f);
		}
	};
	const TArray<int32> Quad = { 0, 1, 2, 1, 3, 2 };

	TArray<FRacingRoadChunk> Chunks = Build({ 63.f, 63.f, 65.f, 65.f }, Quad);
	if (!TestEqual(TEXT("cas 1 : blocs"), Chunks.Num(), 1)) return false;
	TestEqual(TEXT("cas 1 : k"), Chunks[0].Index, 0);
	TestEqual(TEXT("cas 1 : base"), Chunks[0].BaseStationM, 0.f);
	CheckStations(TEXT("cas 1"), Chunks[0], { 63.f, 63.f, 65.f, 65.f });

	Chunks = Build({ 130.f, 130.f, 140.f, 140.f }, Quad);
	if (!TestEqual(TEXT("cas 2 : blocs"), Chunks.Num(), 1)) return false;
	TestEqual(TEXT("cas 2 : k"), Chunks[0].Index, 2);
	TestEqual(TEXT("cas 2 : base"), Chunks[0].BaseStationM, 128.f);
	CheckStations(TEXT("cas 2"), Chunks[0], { 2.f, 2.f, 12.f, 12.f });

	Chunks = Build({ 127.9f, 127.9f, 140.f, 140.f, 150.f }, { 0, 1, 2, 2, 3, 4 });
	if (!TestEqual(TEXT("cas 3 : blocs"), Chunks.Num(), 2)) return false;
	TestEqual(TEXT("cas 3 : premier k"), Chunks[0].Index, 1);
	TestEqual(TEXT("cas 3 : second k"), Chunks[1].Index, 2);
	CheckStations(TEXT("cas 3, bloc 1"), Chunks[0], { 63.9f, 63.9f, 76.f });
	CheckStations(TEXT("cas 3, bloc 2"), Chunks[1], { 12.f, 12.f, 22.f });
	TestEqual(TEXT("cas 3 : sommet 2 duplique"), Chunks[0].Positions[2], Chunks[1].Positions[0]);

	TestEqual(TEXT("cas 4 : indice hors bornes"), Build({ 0.f, 0.f, 1.f, 1.f, 2.f }, { 0, 1, 99 }).Num(), 0);
	return true;
}

#endif
