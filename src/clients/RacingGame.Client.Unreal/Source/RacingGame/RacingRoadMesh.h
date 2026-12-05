#pragma once

#include "CoreMinimal.h"
#include "rg_host.h"

/** Bloc de 64 m (en station) du calque de route (contrat-calque.md). */
struct FRacingRoadChunk
{
	int32 Index = 0;              // k
	float BaseStationM = 0.f;     // 64 * k
	TArray<FVector> Positions;    // cm, repère Unreal (positions de l'hôte telles quelles)
	TArray<FVector> Normals;
	TArray<FVector2D> Uvs;        // (station - BaseStationM, décalage)
	TArray<int32> Triangles;      // indices locaux
};

namespace RacingRoad
{
	constexpr float ChunkLengthM = 64.f;
	/** Découpe le maillage de la superposition ; blocs triés par k croissant. Un triangle avec un indice hors bornes est ignoré. */
	TArray<FRacingRoadChunk> BuildChunks(const rg_vec3* Positions, const rg_vec3* Normals, const rg_vec2* Uvs,
		int32 VertexCount, const int32* Indices, int32 IndexCount);
}
