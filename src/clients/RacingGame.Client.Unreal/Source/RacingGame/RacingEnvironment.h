#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "rg_host.h"
#include "RacingEnvironment.generated.h"

class UDirectionalLightComponent;
class USkyAtmosphereComponent;
class USkyLightComponent;
class UExponentialHeightFogComponent;
class UPostProcessComponent;
class UVolumetricCloudComponent;
class UMaterialInstanceDynamic;
class UMaterialParameterCollection;
class UTexture2D;

/** Etat de meteo lisse, calcule sans rendu (contrat-environnement.md). */
struct FRacingWeatherState { float Cover = 0.3f; float Excess = 0; float FogDensity = 0.0053f; float Saturation = 1.04f; float Heat = 0; bool bInitialized = false; };
namespace RacingWeather
{
	/** Surcharges NaN = pas de forcage. */
	void Step(FRacingWeatherState& State, const rg_weather_view& Weather, float CloudOverride, float RainOverride, float HeatOverride, float Dt);
}

/** Eclairage physique du circuit : soleil, atmosphere, ciel, brouillard, exposition. Valeurs : contrat-environnement.md. */
UCLASS()
class ARacingEnvironment : public AActor
{
	GENERATED_BODY()
public:
	ARacingEnvironment();

	UPROPERTY() TObjectPtr<UDirectionalLightComponent> Sun;
	UPROPERTY() TObjectPtr<USkyAtmosphereComponent> Atmosphere;
	UPROPERTY() TObjectPtr<USkyLightComponent> SkyLight;
	UPROPERTY() TObjectPtr<UExponentialHeightFogComponent> Fog;
	UPROPERTY() TObjectPtr<UPostProcessComponent> Post;
	UPROPERTY() TObjectPtr<UVolumetricCloudComponent> Clouds;

	/** NaN = pas de forcage. Rangees sans effet avant la meteo. */
	void SetOverrides(float CloudCover01, float Rain01, float Heat01);
	/** Intensité de pluie (mm/h) de la dernière image ; une pluie forcée (capture) vaut 50 mm/h à 1. */
	float GetRainRateMmPerHour() const { return RainRate; }
	/** « couverture=<Cover> pluie=<rain> brouillard=<densite> chaleur=<Heat> », 3 decimales. */
	FString Describe() const;

protected:
	virtual void BeginPlay() override;
	virtual void Tick(float DeltaSeconds) override;

private:
	/** Ecrit WakeP0-7, WakeD0-7, WakeCount et WindWake de MPC_RgWind (contrat-souffle.md). */
	void WriteWake(class UMaterialParameterCollectionInstance& Instance) const;
	float OverrideCover = NAN;
	float OverrideRain = NAN;
	float OverrideHeat = NAN;
	UPROPERTY() TObjectPtr<UMaterialInstanceDynamic> CloudMaterial;
	UPROPERTY() TObjectPtr<UTexture2D> CoverageTexture;
	UPROPERTY() TObjectPtr<UMaterialInstanceDynamic> HazeMaterial;
	/** MPC_RgWeather : scalaire OffRoadWetness, écrit à chaque image (contrat-sols.md, « Humidité globale »). */
	UPROPERTY() TObjectPtr<UMaterialParameterCollection> WeatherCollection;
	/** MPC_RgWind (contrat-shader.md) : direction (x, y), U, Um, défilement (cm), interrupteurs ; écrite à chaque image. */
	UPROPERTY() TObjectPtr<UMaterialParameterCollection> WindCollection;
	/** Dernière direction horizontale unitaire du vent (plan x, y) ; repli 45° (celle des nuages) sans vent. */
	FVector2D WindDirection = FVector2D(0.70710678, 0.70710678);
	float LoggedWetness = -1.f;
	FVector2D CloudOffset = FVector2D::ZeroVector;
	FRacingWeatherState Weather;
	float Rain = 0.f;
	float RainRate = 0.f;
};

