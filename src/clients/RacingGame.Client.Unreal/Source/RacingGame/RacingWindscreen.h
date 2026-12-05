#pragma once

#include "CoreMinimal.h"
#include "RacingHostApi.h"
#include "RacingWindscreen.generated.h"

class FRacingCarWipers;
class UMaterialInstanceDynamic;
class UStaticMeshComponent;
class USceneComponent;
class UTexture2D;
class UTextureRenderTarget2D;

/**
 * Gouttes sur le pare-brise (plan 51, contrat-effets.md, « Pare-brise »). L'hôte simule l'eau (rg_host_windscreen_water) ; le client
 * décrit sa vitre (rg_host_set_windscreen, comme WindscreenRain.Create côté Godot), dessine les gouttes dans une cible de rendu
 * (portage de WindscreenDropRaster : ici la pente de la calotte et le masque) et pose M_RgWindscreen en matériau de superposition
 * sur le verre, comme le MaterialOverlay de Godot. -rgwindscreendebug=1 : damier dans le repère UV de la vitre ; 2 : masque des gouttes.
 */
USTRUCT()
struct RACINGGAME_API FRacingWindscreen
{
	GENERATED_BODY()

	/**
	 * Vitre : maillages de visual.nodes.windshield (et descendants). Model : parent des nœuds racines du GLB ; Factor et OriginCm :
	 * repère de VehicleModelNormalizer ; Wipers : balais déjà construits, au repos. Faux (journalisé) sans maillage exploitable.
	 */
	bool Create(UObject* Owner, const TArray<UStaticMeshComponent*>& InPanes, const USceneComponent* Model, double Factor, const FVector& OriginCm,
		const FRacingCarWipers& Wipers);
	/** Géométrie pas encore prise par l'hôte ; nullptr sinon. */
	const rg_windscreen_frame* PendingFrame() const { return bPending ? &Frame : nullptr; }
	void FrameSent() { bPending = false; }
	/** Eau de la dernière image (nullptr : aucune) : dessine les gouttes et pose ou retire la superposition. */
	void Present(UObject* WorldContext, const rg_windscreen_water* Water);

private:
	void SetOverlay(bool bOn);
	void DrawDrops(UObject* WorldContext, const rg_windscreen_water& Water);
	void UploadFilm(const rg_windscreen_water& Water);

	UPROPERTY() TArray<TObjectPtr<UStaticMeshComponent>> Panes;
	UPROPERTY() TArray<TObjectPtr<UMaterialInstanceDynamic>> Overlays;   // une par vitre : repère local propre
	UPROPERTY() TObjectPtr<UTextureRenderTarget2D> DropTarget;
	UPROPERTY() TObjectPtr<UTexture2D> Film;
	UPROPERTY() TObjectPtr<UMaterialInstanceDynamic> DropMaterial;
	rg_windscreen_frame Frame = {};
	bool bPending = false;
	bool bDebug = false;   // superposition posée même sèche
	bool bOverlayOn = false;
	int32 WetImages = 0;
};
