#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Pawn.h"
#include "RacingHostApi.h"
#include "RacingCarDamage.h"
#include "RacingCarLamps.h"
#include "RacingOpponentPawn.generated.h"

class URacingHostSubsystem;

/**
 * Voiture adverse : le modèle importé et ses quatre roues, sans caméra, entrée, habitacle ni écrans. Portage du client Godot : elle applique rg_frame_view.opponents sans rien calculer.
 * Matériaux : les instances posées à l'import (maîtres M_RgCar*).
 */
UCLASS()
class RACINGGAME_API ARacingOpponentPawn : public APawn
{
	GENERATED_BODY()

public:
	ARacingOpponentPawn();

	virtual void Tick(float DeltaSeconds) override;

	/** Construit l'adversaire Index (rg_session_info.opponents) depuis son nodes.json. Faux (journalisé) en cas d'échec. */
	bool Build(const URacingHostSubsystem& Host, int32 Index);

	/** Fantôme du meilleur tour : copie translucide de la voiture du joueur, présentée d'après rg_frame_view.ghost et masquée si ghost_visible vaut 0. Faux (journalisé) en cas d'échec. */
	bool BuildGhost(const URacingHostSubsystem& Host);

	/** Applique la pose et les roues publiées, puis la surface (saleté, mouillé, poussière de frein) de rg_opponent_extra_view. */
	void Present(const rg_opponent_view& View, const rg_opponent_extra_view* Extra = nullptr);

	/** Centre de roue (monde, cm) de la roue 0..3 (AvG, AvD, ArG, ArD). */
	FVector GetWheelCenter(int32 Wheel) const;

private:
	void BindSurfaceMaterials();
	/** Matériau translucide unique (verre des voitures, teinte bleu pâle, opacité 0,35), sans ombre ni collision, sur tous les maillages. */
	bool ApplyGhostMaterial();

	UPROPERTY() TArray<TObjectPtr<UMaterialInstanceDynamic>> BodyMaterials;
	UPROPERTY() TArray<TObjectPtr<UMaterialInstanceDynamic>> RimMaterials;
	UPROPERTY() TObjectPtr<USceneComponent> Body;
	UPROPERTY() TObjectPtr<USceneComponent> Hub[4];
	UPROPERTY() TObjectPtr<USceneComponent> Steering[4];
	UPROPERTY() TObjectPtr<USceneComponent> Spin[4];
	UPROPERTY() TObjectPtr<URacingHostSubsystem> HostSubsystem;
	/** Dégâts publiés par la session (rg_opponent_extra_view), mêmes cibles dmg_<zone> et pièces que le joueur. */
	UPROPERTY() TObjectPtr<URacingCarDamage> Damage;

	/** Phares, feux et lentilles de nuit (plan 89), projecteurs sans ombre. */
	FRacingCarLamps Lamps;

	int32 OpponentIndex = INDEX_NONE;
	FVector WheelRestCm[4];
	float TravelM[4] = { 0, 0, 0, 0 };
	bool bBuilt = false;
	bool bGhost = false;
};
