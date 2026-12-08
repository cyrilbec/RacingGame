#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "Engine/World.h"
#include "Engine/StaticMesh.h"
#include "Components/HierarchicalInstancedStaticMeshComponent.h"
#include "../RacingRender.h"
#include "../RacingTracksideScatter.h"
#include "rg_host.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingRenderScatterTest, "RacingGame.Render.Scatter",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

/** UnrealTracksideScatter : 0, 1, 2 ou 3 paliers visibles pour 0, 50, 100, 150 %, sur des composants de test étiquetés (plan 86). */
bool FRacingRenderScatterTest::RunTest(const FString& Parameters)
{
	using namespace RacingRender;
	UWorld* World = UWorld::CreateWorld(EWorldType::Game, false);
	if (!TestNotNull(TEXT("monde"), World)) return false;
	UStaticMesh* Cube = LoadObject<UStaticMesh>(nullptr, TEXT("/Engine/BasicShapes/Cube.Cube"));
	if (!TestNotNull(TEXT("maillage de test"), Cube)) return false;
	ARacingTracksideScatter* Actor = World->SpawnActor<ARacingTracksideScatter>();
	if (!TestNotNull(TEXT("acteur"), Actor)) return false;
	TArray<FTransform> One;
	One.Add(FTransform::Identity);
	for (int32 Tier = 1; Tier <= 3; ++Tier)
		TestEqual(FString::Printf(TEXT("instance du palier %d"), Tier), Actor->AddTier(*FString::Printf(TEXT("Test%d"), Tier), Cube, One, Tier), 1);
	TArray<UHierarchicalInstancedStaticMeshComponent*> Components;
	Actor->GetComponents<UHierarchicalInstancedStaticMeshComponent>(Components);
	TestEqual(TEXT("trois composants"), Components.Num(), 3);
	const int32 Choices[] = { 0, 50, 100, 150 };
	for (int32 Expected = 0; Expected < 4; ++Expected)
	{
		ApplyScatter(RG_HOST_RENDER_SETTING_UNREAL_TRACKSIDE_SCATTER, Choices[Expected], World);
		int32 Visible = 0;
		for (UHierarchicalInstancedStaticMeshComponent* Component : Components)
		{
			for (int32 Tier = 1; Tier <= 3; ++Tier)
				if (Component->ComponentHasTag(ScatterTierTag(Tier)))
				{
					TestEqual(FString::Printf(TEXT("%d %% : palier %d"), Choices[Expected], Tier), Component->IsVisible(), Tier <= Expected);
					Visible += Component->IsVisible() ? 1 : 0;
				}
		}
		TestEqual(FString::Printf(TEXT("%d %% : paliers visibles"), Choices[Expected]), Visible, Expected);
	}
	World->DestroyWorld(false);
	return true;
}

#endif
