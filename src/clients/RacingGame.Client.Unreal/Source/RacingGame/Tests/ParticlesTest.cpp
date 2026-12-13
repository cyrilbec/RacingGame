#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingParticlePool.h"
#include "../RacingNiagaraFeed.h"
#include "Engine/World.h"
#include "GameFramework/Actor.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingParticlesBallisticTest, "RacingGame.Particles.Ballistic",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

bool FRacingParticlesBallisticTest::RunTest(const FString& Parameters)
{
	const FVector3f Origin(0.f, 0.f, 0.f), Velocity(1000.f, 0.f, 500.f);
	const FVector3f Free = RacingParticles::Position(Origin, Velocity, 0.f, 0.5f);
	TestEqual(TEXT("k=0 x"), Free.X, 500.f, 0.01f);
	TestEqual(TEXT("k=0 y"), Free.Y, 0.f, 0.01f);
	TestEqual(TEXT("k=0 z"), Free.Z, 127.5f, 0.01f);
	const FVector3f Damped = RacingParticles::Position(Origin, Velocity, 2.f, 0.5f);
	TestEqual(TEXT("k=2 x"), Damped.X, 316.06f, 0.01f);
	TestEqual(TEXT("k=2 y"), Damped.Y, 0.f, 0.01f);
	TestEqual(TEXT("k=2 z"), Damped.Z, 67.90f, 0.05f);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingNiagaraFeedTest, "RacingGame.Particles.NiagaraFeed",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

bool FRacingNiagaraFeedTest::RunTest(const FString& Parameters)
{
	// Un lot de trois genres : nombres rangés par genre (Impact et genres inconnus ignorés), sans système.
	// Un éclat de bord de piste (Debris, Car = 255) est poussé et compté comme les autres genres.
	rg_particle_spawn Batch[6] = {};
	Batch[0].kind = 0; Batch[1].kind = 0; Batch[2].kind = 5; Batch[3].kind = 7; Batch[4].kind = 10;
	Batch[5].kind = 11; Batch[5].car = 255;
	FRacingNiagaraFeed Feed;
	Feed.Push(Batch);
	TestFalse(TEXT("sans systeme"), Feed.IsReady());
	TestEqual(TEXT("Smoke"), Feed.LastPushed(0), 2);
	TestEqual(TEXT("Clod"), Feed.LastPushed(5), 1);
	TestEqual(TEXT("Shred"), Feed.LastPushed(7), 1);
	TestEqual(TEXT("Steam"), Feed.LastPushed(1), 0);
	TestEqual(TEXT("Impact"), Feed.LastPushed(10), 0);
	TestEqual(TEXT("Debris monde"), Feed.LastPushed(11), 1);
	Feed.Push(TConstArrayView<rg_particle_spawn>());
	TestEqual(TEXT("lot vide"), Feed.LastPushed(0), 0);

	// Asset absent : Init rend false, sans plantage.
	UWorld* World = UWorld::CreateWorld(EWorldType::Game, false);
	if (!TestNotNull(TEXT("monde"), World)) return false;
	AActor* Owner = World->SpawnActor<AActor>();
	if (TestNotNull(TEXT("acteur"), Owner))
	{
		rg_particle_look Looks[2] = {};
		TestFalse(TEXT("asset absent"), Feed.Init(*Owner, Looks, TEXT("/Game/Generated/Niagara/NS_Absent.NS_Absent")));
		TestFalse(TEXT("pret"), Feed.IsReady());
	}
	World->DestroyWorld(false);
	return true;
}

#endif
