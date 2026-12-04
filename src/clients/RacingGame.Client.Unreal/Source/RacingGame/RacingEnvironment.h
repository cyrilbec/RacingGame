#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "RacingEnvironment.generated.h"

class UDirectionalLightComponent;
class USkyAtmosphereComponent;
class USkyLightComponent;
class UExponentialHeightFogComponent;
class UPostProcessComponent;
class UVolumetricCloudComponent;
class UMaterialInstanceDynamic;
class UTexture2D;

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
	/** « couverture=<Cover> pluie=<rain> brouillard=<densite> chaleur=<Heat> », 3 decimales. */
	FString Describe() const;

protected:
	virtual void BeginPlay() override;
	virtual void Tick(float DeltaSeconds) override;

private:
	float OverrideCover = NAN;
	float OverrideRain = NAN;
	float OverrideHeat = NAN;
	UPROPERTY() TObjectPtr<UMaterialInstanceDynamic> CloudMaterial;
	UPROPERTY() TObjectPtr<UTexture2D> CoverageTexture;
	FVector2D CloudOffset = FVector2D::ZeroVector;
	float Cover = 0.f;
	float Rain = 0.f;
	float FogDensity = 0.0053f;
	float Heat = 0.f;
};

