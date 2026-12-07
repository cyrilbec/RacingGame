#include "RacingGameStrict.h"
#include "RacingRoadMesh.h"

TArray<FRacingRoadChunk> RacingRoad::BuildChunks(const rg_vec3* Positions, const rg_vec3* Normals, const rg_vec2* Uvs,
	int32 VertexCount, const int32* Indices, int32 IndexCount)
{
	TArray<FRacingRoadChunk> Chunks;
	TArray<TMap<int32, int32>> LocalIndices;   // indice global -> indice local, un par bloc
	TMap<int32, int32> SlotByK;
	for (int32 T = 0; T + 2 < IndexCount; T += 3)
	{
		const int32 Corner[3] = { Indices[T], Indices[T + 1], Indices[T + 2] };
		if (Corner[0] < 0 || Corner[0] >= VertexCount || Corner[1] < 0 || Corner[1] >= VertexCount || Corner[2] < 0 || Corner[2] >= VertexCount) continue;
		const float Station = FMath::Min3(Uvs[Corner[0]].x, Uvs[Corner[1]].x, Uvs[Corner[2]].x);
		const int32 K = FMath::FloorToInt32(Station / ChunkLengthM);
		int32 Slot;
		if (const int32* Found = SlotByK.Find(K)) Slot = *Found;
		else
		{
			Slot = Chunks.AddDefaulted();
			LocalIndices.AddDefaulted();
			Chunks[Slot].Index = K;
			Chunks[Slot].BaseStationM = ChunkLengthM * K;
			SlotByK.Add(K, Slot);
		}
		FRacingRoadChunk& Chunk = Chunks[Slot];
		for (const int32 Global : Corner)
		{
			int32 Local;
			if (const int32* Found = LocalIndices[Slot].Find(Global)) Local = *Found;
			else
			{
				const rg_vec3& P = Positions[Global];
				const rg_vec3& N = Normals[Global];
				Local = Chunk.Positions.Emplace(P.x, P.y, P.z);
				Chunk.Normals.Emplace(N.x, N.y, N.z);
				Chunk.Uvs.Emplace(Uvs[Global].x - Chunk.BaseStationM, Uvs[Global].y);
				LocalIndices[Slot].Add(Global, Local);
			}
			Chunk.Triangles.Add(Local);
		}
	}
	Chunks.Sort([](const FRacingRoadChunk& A, const FRacingRoadChunk& B) { return A.Index < B.Index; });
	return Chunks;
}
