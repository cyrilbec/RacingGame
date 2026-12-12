#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "rg_host.h"
#include "RacingTracksideMotion.generated.h"

class UStaticMeshComponent;

/**
 * Objets mobiles de bord de piste (famille 2 de la table de liaison, API 26) : chaque pose publiée par l'hôte est appliquée au visuel.
 * Racine : instance posée à l'import que cite sa liaison « replace » (fichier#rang), masquée dans ARacingTrackside et remplacée par un composant mobile ;
 * transformée = correction du maillage importé, décalage d'origine du visuel (repère du corps), pose. Pièce (parent) : boîte de ses demi-dimensions.
 * Visibilité : drapeau 1 de l'objet ; une pièce exige en plus le drapeau 4 de son parent. Aucune clé propre à un circuit ni à un objet.
 * Barrières de pneus (famille 1) hors de ce composant.
 */
UCLASS()
class ARacingTracksideMotion : public AActor
{
	GENERATED_BODY()

public:
	ARacingTracksideMotion();
	virtual void Tick(float DeltaSeconds) override;

private:
	struct FMover
	{
		int32 Binding = INDEX_NONE;
		int32 Parent = INDEX_NONE;
		UStaticMeshComponent* Mesh = nullptr;   // tenu par Components
		/** Transformée du maillage dans le repère du corps (moteur, cm) : appliquée avant la pose. */
		FTransform Local;
	};

	/** Crée les composants depuis la table de liaison ; vrai une fois la table lue (même vide). */
	bool Build(TConstArrayView<rg_trackside_binding> Bindings);
	UStaticMeshComponent* AddMesh(UStaticMesh* Mesh, const FString& Name);

	TArray<FMover> Movers;
	/** Composants tenus pour le ramasse-miettes. */
	UPROPERTY() TArray<TObjectPtr<UStaticMeshComponent>> Components;
	/** Rang de pose par rang de liaison, renouvelé à chaque image. */
	TArray<int32> PoseOfBinding;
	bool bBuilt = false;
	bool bShown = true;
};
