#pragma once

#include "CoreMinimal.h"
#include "RacingVehicleScene.h"

class AActor;
class UInstancedStaticMeshComponent;
class ULightComponent;
class UMaterialInstanceDynamic;
class UWorld;

/**
 * Éclairage de nuit d'une spéciale (plan 89, contrat-eclairage-circuits.md), portage de NightLights.cs (Godot) : sources réelles en candela,
 * appareils visibles (émissif seul) et matériaux émissifs de la scène (fenêtres, enseignes, projecteurs). Données publiées par l'hôte
 * (bloc nightLights de rg_content_describe_stage, matériaux déjà résolus en noms d'asset) : le client ne lit aucun fichier de circuit ; rien n'est posé dans la
 * carte. Tout est éteint tant que le ciel est en mode 0, que view.sky.track_lights_on vaut 0 ou que le réglage « Éclairage des circuits » est
 * coupé ; émissifs × view.sky.emissive_scale. La part allumée (litFraction) d'un matériau émissif s'applique en moyenne à toute la surface :
 * le matériau est partagé entre ses instances, aucun tirage par instance.
 */
class RACINGGAME_API FRacingNightLights
{
public:
	/** Plafond de sources réelles (contrat-eclairage-circuits.md) : valeur de départ, revue au prompt 12. Constante de check_night_lights.py. */
	static constexpr int32 MaxLights = 128;
	/** Distance au-delà de laquelle une source n'est plus dessinée (cm), avec son fondu. */
	static constexpr float CutoffCm = 30000.f;
	static constexpr float CutoffFadeCm = 5000.f;

	/** Crée sources, appareils et surfaces émissives d'après la description de l'hôte ; Owner porte les composants. */
	void Create(AActor* Owner, UWorld* World, const FString& StageId, const RacingStageScene::FNightLights& Night);

	/** Une image : bActive = mode du ciel non nul ; bTrackLightsOn = view.sky.track_lights_on ; le réglage 44 est lu ici. */
	void Present(bool bActive, bool bTrackLightsOn, float EmissiveScale);

	int32 NumLights() const { return Lights.Num(); }
	int32 NumFixtures() const { return FixtureCount; }
	int32 NumEmissiveSurfaces() const { return Emissive.Num(); }

private:
	struct FFixtureGroup
	{
		UInstancedStaticMeshComponent* Mesh = nullptr;
		UMaterialInstanceDynamic* Material = nullptr;
		float Nits = 0.f;
		FLinearColor Color = FLinearColor::White;
	};
	struct FEmissiveSurface
	{
		UMaterialInstanceDynamic* Material = nullptr;
		FName Factor, Strength;   // Strength : NAME_None quand le matériau n'a que le facteur (le facteur porte alors les nits)
		FLinearColor RestFactor = FLinearColor::Black;
		float RestStrength = 1.f;
		float Nits = 0.f;         // × litFraction
		FLinearColor Color = FLinearColor::White;
	};

	void BuildFixtures(AActor* Owner, const TArray<RacingStageScene::FNightFixture>& Items);
	void BuildEmissive(UWorld* World, const TArray<RacingStageScene::FNightEmissive>& Items);
	void Write(float Scale);

	TArray<TObjectPtr<ULightComponent>> Lights;
	TArray<FFixtureGroup> Fixtures;
	TArray<FEmissiveSurface> Emissive;
	int32 FixtureCount = 0;
	bool bOn = false;
	float LastScale = -1.f;
};
