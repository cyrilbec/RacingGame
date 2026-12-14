#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "rg_host.h"
#include "RacingNightLights.h"
#include "RacingVehicleScene.h"
#include "RacingEnvironment.generated.h"

class UDirectionalLightComponent;
class UStaticMeshComponent;
class USkyAtmosphereComponent;
class USkyLightComponent;
class UExponentialHeightFogComponent;
class UPostProcessComponent;
class UVolumetricCloudComponent;
class UMaterialInstanceDynamic;
class UMaterialParameterCollection;
class UTexture2D;

struct FRacingSkyState;

/** Etat de meteo lisse, calcule sans rendu (contrat-environnement.md). */
struct FRacingWeatherState
{
	float Cover = 0.3f; float FogDensity = 0.0053f; float Saturation = 1.04f; float Heat = 0;
	/** Facteurs de view.weather.look (contrat-meteo-telemetrie.md), appliqués à la base sèche des composants. */
	float SunFactor = 1.f; float AmbientEnergyFactor = 1.f; float BackgroundFactor = 1.f; float AmbientColorWeight = 0.f; float CloudWeight = 0.f;
};
namespace RacingWeather
{
	/** Applique view.weather_fx (couverture, mirage) et règle brouillard et saturation. Surcharges NaN = pas de forcage. */
	void Apply(FRacingWeatherState& State, const rg_weather_view& Weather, const rg_weather_fx_view& Fx, float CloudOverride, float RainOverride, float HeatOverride);
}

/** Eclairage physique du circuit : soleil, atmosphere, ciel, brouillard, exposition. Valeurs : contrat-environnement.md. */
UCLASS()
class ARacingEnvironment : public AActor
{
	GENERATED_BODY()
public:
	ARacingEnvironment();

	/**
	 * Réglages d'image de la spéciale (look.render.unreal) : exposition de base (le mode photo s'y ajoute), luminance du ciel, courbe de tons,
	 * contraste d'étalonnage et des ombres, vignettage. Valeurs par défaut = réglage validé ; lus par BeginPlay depuis la description de l'hôte.
	 */
	RacingStageScene::FRenderLook RenderLook;
	/** Pose sur les composants les réglages de RenderLook qui ne dépendent pas du préréglage (ciel, exposition, courbe de tons, ombres locales). */
	void ApplyRenderLook();

	UPROPERTY() TObjectPtr<UDirectionalLightComponent> Sun;
	UPROPERTY() TObjectPtr<USkyAtmosphereComponent> Atmosphere;
	/** Lune (plan 89) : seconde lumière directionnelle d'atmosphère (indice 1), éteinte en mode 0 et sous l'horizon. */
	UPROPERTY() TObjectPtr<UDirectionalLightComponent> Moon;
	UPROPERTY() TObjectPtr<USkyLightComponent> SkyLight;
	UPROPERTY() TObjectPtr<UExponentialHeightFogComponent> Fog;
	UPROPERTY() TObjectPtr<UPostProcessComponent> Post;
	UPROPERTY() TObjectPtr<UVolumetricCloudComponent> Clouds;

	/** NaN = pas de forcage. Rangees sans effet avant la meteo. */
	void SetOverrides(float CloudCover01, float Rain01, float Heat01);
	/** Paramètres de pluie de la dernière image (view.weather_fx) ; une pluie forcée (capture) fixe rain_amount01. */
	const rg_weather_fx_view& GetRainFx() const { return RainFx; }
	/** « couverture=<Cover> pluie=<rain> brouillard=<densite> chaleur=<Heat> », 3 decimales. */
	FString Describe() const;

protected:
	virtual void BeginPlay() override;
	virtual void Tick(float DeltaSeconds) override;

private:
	/** Lune, dome d'étoiles (plan 89) ; sans effet en mode 0. */
	void TickNight(const FRacingSkyState& Sky);
	/** Rayon du dôme (cm) : 50 km, au-delà du relief proche. */
	static constexpr float NightDomeRadiusCm = 5000000.f;
	/** Ecrit WakeP0-7, WakeD0-7, WakeCount et WindWake de MPC_RgWind (contrat-souffle.md). */
	void WriteWake(class UMaterialParameterCollectionInstance& Instance) const;
	/** Sources, appareils et surfaces émissives de la spéciale (plan 89). */
	FRacingNightLights NightLights;
	float OverrideCover = NAN;
	float OverrideRain = NAN;
	float OverrideHeat = NAN;
	UPROPERTY() TObjectPtr<UMaterialInstanceDynamic> CloudMaterial;
	UPROPERTY() TObjectPtr<UTexture2D> CoverageTexture;
	UPROPERTY() TObjectPtr<UMaterialInstanceDynamic> HazeMaterial;
	/** Dôme d'étoiles et disque lunaire (M_RgNightSky, rg_night_sky.py), centré sur la caméra ; caché en mode 0 et de jour. */
	UPROPERTY() TObjectPtr<UStaticMeshComponent> NightDome;
	UPROPERTY() TObjectPtr<UMaterialInstanceDynamic> NightMaterial;
	/** MPC_RgWeather : scalaire OffRoadWetness, écrit à chaque image (contrat-sols.md, « Humidité globale »). */
	UPROPERTY() TObjectPtr<UMaterialParameterCollection> WeatherCollection;
	/** MPC_RgWind (contrat-shader.md) : direction (x, y), U, Um, défilement (cm), interrupteurs ; écrite à chaque image. */
	UPROPERTY() TObjectPtr<UMaterialParameterCollection> WindCollection;
	/** Dernière direction horizontale unitaire du vent (plan x, y) ; repli 45° (celle des nuages) sans vent. */
	FVector2D WindDirection = FVector2D(0.70710678, 0.70710678);
	float LoggedWetness = -1.f;
	/** Base sèche relevée sur les composants au démarrage (BeginPlay) ; les facteurs de la météo s'y appliquent à chaque image. */
	float DrySunIntensity = 100000.f;
	float DrySkyIntensity = 1.f;
	FLinearColor DrySkyColor = FLinearColor::White;
	FLinearColor DryBackground = FLinearColor::White;
	FLinearColor DryFogColor = FLinearColor::Black;
	float DryFogSkyAffect = 1.f;
	FLinearColor DryDirectionalInscattering = FLinearColor::Black;
	/** Heure choisie (view.sky) : mode date actif à l'image précédente, dernière direction vers le soleil (recapture du SkyLight au-delà de 0,5°). */
	bool bSkyWasActive = false;
	FVector LastSunDirection = FVector::UpVector;
	/** Plan 90 : dernière orientation de la lune appliquée, interpolation de 0,5 s de l'énergie et de l'exposition (jamais de la direction), recapture lente du SkyLight. */
	FVector LastMoonDirection = FVector::UpVector;
	bool bSkyRealtimeApplied = true;
	float SkySinceCapture = 0.f;
	float SkyTransition = 1.f;
	/** Facteurs de départ, d'arrivée et courants : soleil, ciel (brouillard), lune, décalage d'exposition, gain des astres. */
	float SkyFrom[5] = { 1.f, 1.f, 0.f, 0.f, 1.f };
	float SkyTarget[5] = { 1.f, 1.f, 0.f, 0.f, 1.f };
	float SkyCurrent[5] = { 1.f, 1.f, 0.f, 0.f, 1.f };
	FRacingWeatherState Weather;
	float Rain = 0.f;
	rg_weather_fx_view RainFx = {};
};

