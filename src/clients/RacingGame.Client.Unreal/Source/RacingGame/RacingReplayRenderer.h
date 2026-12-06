#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "RacingReplayCameras.h"
#include "RacingReplayRenderer.generated.h"

class ARacingCarPawn;
class ARacingEnvironment;
class URacingHostSubsystem;

namespace RacingReplayRender
{
	/** La ligne de commande porte -rgreplayrender=. Remplit Path si non nul. */
	RACINGGAME_API bool IsRequested(FString* Path = nullptr);
}

/**
 * Rendu hors ligne d'un rejeu (-rgreplayrender=<json>, contrat-rejeu.md « Tâche de rendu ») : pour chaque image de sortie,
 * l'hôte (rejeu à pas fixe) avance de 1/fps, la caméra est posée, l'image s'accumule sans avancer l'hôte, puis frame_<n:06>.png.
 * Le moteur tourne à pas fixe ; pendant l'accumulation le temps du monde est figé (dilatation minimale).
 */
UCLASS()
class ARacingReplayRenderer : public AActor
{
	GENERATED_BODY()
public:
	ARacingReplayRenderer();

	/** Lit la tâche ; faux (journalisé) si illisible ou incomplète. */
	bool LoadTask(const FString& Path);
	void SetEnvironment(ARacingEnvironment* InEnv) { Env = InEnv; }

	virtual void Tick(float DeltaSeconds) override;

private:
	enum class EStage : uint8 { WaitHost, Settle, PreRoll, Advance, Accumulate, WaitFile, Done };

	/** Moteur à pas fixe, taille, préréglage Ultra et réglages du mode. Faux (journalisé) si le mode n'est pas obtenu. */
	bool Setup();
	/** L'image suivante du moteur avance l'hôte de Seconds (0 : image présentée sans avancer), temps du monde normal. */
	void RequestStep(ARacingCarPawn& Pawn, float Seconds);
	void FreezeWorld();
	/** Path tracer : un paramètre de matériau modifié relance ou non l'accumulation. */
	void InvalidateOnMaterials(bool bInvalidate);
	void Fail(const FString& Why);
	void Finish();
	FString FramePath(int32 Index) const;
	URacingHostSubsystem* GetHostSubsystem() const;
	ARacingCarPawn* FindPawn() const;

	FString OutDir;
	int32 Fps = 60, Width = 1920, Height = 1080, Samples = 256;
	double StartSeconds = 0.0, DurationSeconds = 0.0;
	bool bPathTracer = false;
	/** Coupes de la tâche : l'hôte tient les caméras de rejeu et n'accepte pas de plan externe ; la liste est validée puis ignorée. */
	int32 IgnoredCameraCuts = 0;

	UPROPERTY() TObjectPtr<ARacingEnvironment> Env;

	EStage Stage = EStage::WaitHost;
	int32 Counter = 0;
	int32 Frame = 0;
	int32 FrameCount = 0;
	int32 Failures = 0;
	double BeginWall = 0.0, FrameWall = 0.0;
	bool bTaskOk = false;
};
