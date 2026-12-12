#pragma once

#include "CoreMinimal.h"
#include "Components/ActorComponent.h"
#include "RacingDashboardScreen.h"
#include "RacingDashboard.generated.h"

class UCanvas;
class UCanvasRenderTarget2D;
class UMaterialInstanceDynamic;
class UMaterialInterface;
class USceneComponent;
class FRacingDashScreen;

/**
 * Écrans de bord (plan 53, contrat-habitacle.md, « Écrans »), portage de VehicleDashboardDisplay.cs (Godot) : pour `dashboard` et
 * `lap_timer` de rg_vehicle_visual_info, une toile width_px × height_px dessinée à 30 Hz en vue intérieure et posée par
 * M_RgDashScreen sur les maillages sous `node`. Les écrans sont décrits en JSON (rg_display_info.screen) et dessinés par
 * FRacingDashScreen avec les valeurs de view.dash_screen.elements ; un écran sans description garde la texture du modèle.
 * -rgdashdebug=1 : damier numéroté sur tous les écrans ; -rgdashnits=<n> : luminance (250 par défaut). Journal : RG_DASH.
 * Voyants : les nœuds de `dashboard_light_nodes` reçoivent chacun une instance de M_RgCarTrim, émission recopiée de
 * view.dash_screen.lights (même ordre), à chaque changement.
 */
UCLASS()
class RACINGGAME_API URacingDashboard : public UActorComponent
{
	GENERATED_BODY()

public:
	/**
	 * Construit les écrans ; FindNode cherche par nom court (dernier segment du chemin). Rend leur nombre.
	 * PackageDirectory : dossier du paquet du véhicule (police et images des écrans).
	 */
	int32 Build(const rg_vehicle_visual_info& Visual, const FString& PackageDirectory, TFunctionRef<USceneComponent*(const FString&)> FindNode);
	/** Une image : suit les valeurs et redessine (30 Hz au plus) ; hors vue intérieure, la dernière image reste. */
	void Present(const rg_frame_view& View, bool bInterior);
	/** Gain de nuit (plan 89) : EmissiveScale x nightDim ; 1 de jour. Multiplie la luminance des écrans et l'émission des voyants. */
	void SetNightGain(float Gain);
	/** Message de l'habitacle (valeur changée par le pilote), sur l'écran principal. */
	void Notify(const FString& Message);

private:
	void BuildLights(const rg_vehicle_visual_info& Visual, TFunctionRef<USceneComponent*(const FString&)> FindNode);
	void PresentLights(const rg_frame_view& View);
	bool AddScreen(const rg_display_info& Info, const TCHAR* Label, bool bMain, const FString& PackageDirectory,
		TFunctionRef<USceneComponent*(const FString&)> FindNode);
	void Paint(int32 Screen, UCanvas* Canvas, int32 Width, int32 Height);
	UFUNCTION() void PaintFirst(UCanvas* Canvas, int32 Width, int32 Height) { Paint(0, Canvas, Width, Height); }
	UFUNCTION() void PaintSecond(UCanvas* Canvas, int32 Width, int32 Height) { Paint(1, Canvas, Width, Height); }

	UPROPERTY() TArray<TObjectPtr<UCanvasRenderTarget2D>> Targets;
	UPROPERTY() TArray<TObjectPtr<UMaterialInstanceDynamic>> Materials;
	UPROPERTY() TObjectPtr<UMaterialInterface> Master;
	/** Un élément par voyant de la description, nul si son nœud n'a pas de maillage. */
	UPROPERTY() TArray<TObjectPtr<UMaterialInstanceDynamic>> LightMaterials;
	TArray<rg_dash_led_view> LightsShown;
	TArray<TUniquePtr<FRacingDashScreen>> Screens;
	/** Écran du chrono (page lap_timer_page) pour chaque élément de Screens. */
	TArray<bool> ScreenIsSecond;
	int32 MainScreen = INDEX_NONE;
	double NextDrawSeconds = 0.0;
	bool bDrawn = false;
	bool bDebug = false;
	float Nits = 250.f;
	float NightGain = 1.f;
};
