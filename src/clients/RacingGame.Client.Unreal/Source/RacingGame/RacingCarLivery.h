#pragma once

#include "CoreMinimal.h"
#include "RacingHostApi.h"
#include "RacingVehicleScene.h"

namespace RacingCarLivery
{
	/**
	 * Livrée choisie (rg_vehicle_visual_info.livery_id, publiée par l'hôte pour le joueur comme pour chaque adversaire) : remplace la texture de base
	 * du matériau désigné par la description sur les maillages de Nodes. Sans effet pour la livrée du modèle. Renvoie le nombre d'emplacements changés.
	 */
	int32 Apply(UObject* Outer, const TArray<USceneComponent*>& Nodes, const RacingVehicleScene::FScene& Scene, const FString& VehicleId, const rg_vehicle_visual_info* Visual);
}
