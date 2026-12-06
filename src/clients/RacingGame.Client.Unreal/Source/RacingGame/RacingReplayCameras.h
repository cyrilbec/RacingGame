#pragma once

#include "CoreMinimal.h"
#include "Components/ActorComponent.h"
#include "RacingHostApi.h"
#include "RacingReplayCameras.generated.h"

class ARacingCarPawn;
class URacingHostSubsystem;

namespace RacingReplayCameras
{
	/** La ligne de commande porte -rgreplaycams=1 : l'hôte tient les caméras de rejeu (option replay_cameras). */
	RACINGGAME_API bool IsRequested();
}

/**
 * Caméras d'un rejeu tenues par l'hôte (option replay_cameras) : plan, poursuite, postes TV et vue intérieure de l'embarquée sont
 * décidés côté hôte. Le client applique view.camera (pose, champ, replay_shot) : la voiture la pose dans Present ; ce composant ne
 * signale que la coupe, pour repartir de l'historique temporel de l'image.
 */
UCLASS()
class RACINGGAME_API URacingReplayCameras : public UActorComponent
{
	GENERATED_BODY()

public:
	/** La dernière mise à jour a changé de plan (replay_shot) ou de poste TV (pose fixe qui change). */
	bool CutThisUpdate() const { return bCut; }

	/** À appeler avec l'image de l'hôte, avant ARacingCarPawn::Present. Sans rejeu actif : rien. */
	void Update(const rg_frame_view& View);

private:
	FVector LastTvPosition = FVector::ZeroVector;
	int32 LastShot = -1;
	bool bCut = false;
};
