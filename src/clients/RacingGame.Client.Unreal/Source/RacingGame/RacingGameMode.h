#pragma once

#include "CoreMinimal.h"
#include "Containers/Ticker.h"
#include "GameFramework/GameModeBase.h"
#include "RacingGameMode.generated.h"

class FRacingLoadingScreen;
class URacingHostSubsystem;
struct FStreamableHandle;

/**
 * Crée et démarre l'hôte natif ; la voiture (ARacingCarPawn, pawn par défaut) le fait tourner à chaque image.
 * En jeu, le chargement est réparti sur plusieurs images derrière l'écran de chargement et Super::StartPlay est différé ;
 * sans rendu, en capture, rendu hors ligne ou test automatisé, tout se fait d'un bloc dans StartPlay.
 */
UCLASS()
class RACINGGAME_API ARacingGameMode : public AGameModeBase
{
	GENERATED_BODY()

public:
	ARacingGameMode();

	virtual void StartPlay() override;
	virtual void EndPlay(const EEndPlayReason::Type EndPlayReason) override;
	virtual void BeginDestroy() override;

private:
	/** Une étape : libellé et barre affichés, puis le travail, rappelé à chaque image tant qu'il rend faux. */
	struct FLoadStep
	{
		FString Label;
		float Fraction = 0.f;
		TFunction<bool()> Work;
	};

	void LoadBehindScreen();
	void CreateSessionHost(URacingHostSubsystem& Host);
	/** Acteurs de la partie puis Super::StartPlay (BeginPlay du monde, dont la construction de la voiture). */
	void FinishStartPlay(bool bRender, const FString& RenderPath, bool bHostForRender, bool bLevelChange, URacingHostSubsystem* HostForCapture, const FString& CapturePath);
	/** Lit en tâche de fond les maillages des voitures, en faisant avancer la barre de From à To. */
	TFunction<bool()> PreloadVehicles(TFunction<TArray<FString>()> VehicleIds, float From, float To);
	bool TickLoading(float DeltaSeconds);
	void StopLoading();

	TArray<FLoadStep> Steps;
	TSharedPtr<FRacingLoadingScreen> Screen;
	/** Maillages gardés en mémoire jusqu'à la construction des voitures. */
	TArray<TSharedPtr<FStreamableHandle>> Preloads;
	FTSTicker::FDelegateHandle LoadingTicker;
	int32 FramesToWait = 0;
	bool bStepShown = false;
};
