#pragma once

#include "CoreMinimal.h"
#include "Components/ActorComponent.h"
#include "RacingCarDamage.generated.h"

class USkeletalMeshComponent;
class USceneComponent;
struct rg_damage_view;

/** Cible de morphing dmg_<zone> d'un maillage squelettique importé, avec l'indice de zone (rg_damage_view.zone_weight01). */
USTRUCT()
struct FRacingDamageMorph
{
	GENERATED_BODY()

	UPROPERTY() TObjectPtr<USkeletalMeshComponent> Mesh;
	FName Target;
	int32 Zone = 0;
};

/**
 * Dégâts visibles du joueur, comme VehicleDamageVisualizer (Godot) : poids des cibles dmg_<zone> pris dans rg_damage_view,
 * pièces dmg_splitter et dmg_wing cachées quand elles sont détachées. Aucune règle de simulation ici.
 */
UCLASS()
class RACINGGAME_API URacingCarDamage : public UActorComponent
{
	GENERATED_BODY()

public:
	/**
	 * Relie les cibles : Candidates = composants des nœuds de nodes.json (ceux qui portent une cible dmg_<zone> sont retenus),
	 * ZoneNames = visual.damage_zone_names, FindNode = composant d'un nœud par son nom (dmg_splitter, dmg_wing).
	 */
	void Bind(const TArray<TObjectPtr<USceneComponent>>& Candidates, const TArray<FString>& ZoneNames,
		TFunctionRef<USceneComponent*(const FString&)> FindNode);
	/** Applique une image de dégâts ; les forçages de capture remplacent les valeurs publiées. */
	void Present(const rg_damage_view& Damage);
	/** Même application pour un adversaire : poids de zone (10, rg_opponent_extra_view.zone_weight01) et pièces arrachées. */
	void Present(const float* ZoneWeights, bool bSplitterDetached, bool bWingDetached);
	/** Forçages de capture : poids imposé à toutes les zones (0-1) et détachement (>= 0,5 = détaché) ; NaN = pas de forçage. */
	void SetOverrides(float Weight, float Detach);

	int32 GetTargetCount() const { return Morphs.Num(); }

private:
	UPROPERTY() TArray<FRacingDamageMorph> Morphs;
	UPROPERTY() TObjectPtr<USceneComponent> Splitter;
	UPROPERTY() TObjectPtr<USceneComponent> Wing;
	float ForcedWeight = NAN, ForcedDetach = NAN;
};
