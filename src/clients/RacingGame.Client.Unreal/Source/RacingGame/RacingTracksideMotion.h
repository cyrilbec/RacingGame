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
 * Racine : drapeau 1 et pas drapeau 4 (cassé) ; pièce : drapeau 1 et drapeau 4 du parent. Nœuds GLB replace : maillages SM_TS_* de la table du prompt 12. Aucune clé propre à un circuit ni à un objet.
 * Barrières de pneus (famille 1) hors de ce composant.
 */
UCLASS()
class ARacingTracksideMotion : public AActor
{
	GENERATED_BODY()

public:
	ARacingTracksideMotion();
	virtual void Tick(float DeltaSeconds) override;

	/** Clé de liaison « fichier#replace#json » lue : fichier, nœud GLB (json « node ») et rangs développés des « indices ». */
	struct FReplaceKey
	{
		FString File;
		FString Node;
		TArray<int32> Ranks;
	};
	/** Vrai si le mode de la clé est replace ; json absent ou illisible : nœud et rangs vides. */
	static bool ParseReplaceKey(const FString& Key, FReplaceKey& Out);
	/** Racine : bit 0 et pas bit 2 (cassé). Morceau : bit 0 et bit 2 du parent (flags du parent). */
	static bool IsVisible(uint32 Flags, bool bPiece, uint32 ParentFlags);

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
	/** Table du prompt 12 (Content/Imported/Stages/<stage>/trackside_visuals.json) : nœud GLB -> chemin du maillage SM_TS_*. */
	void LoadNodeMeshes();
	UStaticMeshComponent* AddMesh(UStaticMesh* Mesh, const FString& Name);

	TMap<FString, FString> NodeMeshes;
	TArray<FMover> Movers;
	/** Composants tenus pour le ramasse-miettes. */
	UPROPERTY() TArray<TObjectPtr<UStaticMeshComponent>> Components;
	/** Rang de pose par rang de liaison, renouvelé à chaque image. */
	TArray<int32> PoseOfBinding;
	bool bBuilt = false;
	bool bShown = true;
};
