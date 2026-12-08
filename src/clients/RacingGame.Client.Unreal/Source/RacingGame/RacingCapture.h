#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "RacingCapture.generated.h"

class ARacingEnvironment;
class ARacingCarPawn;
class URacingHostSubsystem;

namespace RacingCapture
{
	/** Repère de route : centre (cm) et direction horizontale unitaire. */
	struct FRoadPoint
	{
		FVector Center = FVector::ZeroVector;
		FVector Forward = FVector::ForwardVector;
	};

	struct FPose
	{
		FVector Location = FVector::ZeroVector;
		FRotator Rotation = FRotator::ZeroRotator;
	};

	/** Pose d'une vue (contrat-capture.md, « Pose d'une vue ») ; offset et height en mètres, pitchDeg négatif = vers le bas. */
	RACINGGAME_API FPose ComputePose(const FRoadPoint& Here, const FRoadPoint& Ahead, float OffsetM, float HeightM, float PitchDeg);

	/** Pose d'une vue « car » : lacet depuis l'avant de la voiture (sens trigonometrique vu de dessus, 90 = gauche), distance et hauteur en metres, vise Centre + 40 cm. Forward horizontal unitaire. */
	RACINGGAME_API FPose ComputeCarPose(const FVector& Centre, const FVector& Forward, float YawDeg, float DistanceM, float HeightM, float PitchDeg);

	/** La ligne de commande porte -rgcapture=. Remplit Path si non nul. */
	RACINGGAME_API bool IsRequested(FString* Path = nullptr);
}

/** Tâche de capture (-rgcapture=<json>) : une vue après l'autre, une étape par image. Voir contrat-capture.md. */
UCLASS()
class ARacingCaptureDirector : public AActor
{
	GENERATED_BODY()
public:
	ARacingCaptureDirector();

	/** Lit la tâche ; faux (journalisé) si illisible. */
	bool LoadTask(const FString& Path);
	void SetEnvironment(ARacingEnvironment* InEnv) { Env = InEnv; }

	virtual void Tick(float DeltaSeconds) override;

private:
	struct FView
	{
		FString Name;
		FString StationText;
		double StationNumber = 0.0;
		bool bStartStation = false;
		float Offset = 0.f, Height = 1.f, LookAhead = 0.f, PitchDeg = 0.f;
		// Vue « car » (champ JSON car) : posee relativement a la voiture.
		bool bCar = false;
		float CarYaw = 0.f, CarDistance = 0.f, CarHeight = 0.f, CarPitch = 0.f;
		// Vue « cockpit » (champ JSON cockpit) : caméra de l'hôte en vue intérieure (view_index 2), sans pose forcée.
		bool bCockpit = false;
		// Vue demandée à l'hôte avec « cockpit » (champ JSON viewIndex ; 2 = intérieur).
		int32 HostViewIndex = 2;
		// Vue « retro » (champ JSON retro, suppose cockpit) : position interieure, visee sur le retroviseur central, champ vertical 40 deg.
		bool bRetro = false;
	};
	enum class EStage : uint8 { WaitHost, Settle, Pose, Cockpit, Wait, Shot, WaitFile, Done };

	void Fail(const FString& Why);
	void Finish();
	void BeginSettle();
	bool PoseView(const FView& View);
	URacingHostSubsystem* GetHostSubsystem() const;
	ARacingCarPawn* FindPawn() const;
	FString PngPath(const FView& View) const;

	FString OutDir, Prefix, ListCVars;
	int32 Quality = 2, Width = 1920, Height = 1080;
	float FovVerticalDeg = 72.f;
	int32 SettleFrames = 120, ViewFrames = 90, GpuFrames = 60;
	float CloudCover = NAN, Rain = NAN, Heat = NAN;
	// Forcages de carrosserie (disques en degres C, salete 0-1) : NaN = pas de forcage.
	float DiscTempC = NAN, DirtForce = NAN;
	// Forçage des gerbes (kg/s par roue, arc et jet) : NaN = débits de l'hôte.
	// Forçage de la fumée des pneus (kg/s par roue, à l'arrêt) : NaN = émissions de l'hôte.
	// Forçage des balais (part du balayage, 0 = repos, 1 = fin de course) : NaN = pose publiée par l'hôte.
	float WiperSweep = NAN;
	// Forçages des dégâts (poids de toutes les zones 0-1, détachement lame et aileron) : NaN = données de l'hôte.
	float DamageWeight = NAN, DamageDetach = NAN;
	// Forçage de l'overlay « Performances graphiques » pour cette capture seule : -1 = réglage de l'hôte.
	int32 PerfOverlay = -1;
	// Mise en marche des balais par la touche liée à « changer de mode » : nombre d'appuis (1 intermittent, 2 lent, 3 rapide) et code RG.
	int32 WiperPresses = 0, WiperKey = 0;
	// Adversaires attendus (la requête de session les porte) : 0 = aucun contrôle.
	int32 Opponents = 0;
	TArray<FString> Exec;
	TArray<FView> Views;

	UPROPERTY() TObjectPtr<ARacingEnvironment> Env;

	EStage Stage = EStage::WaitHost;
	int32 Counter = 0;
	int32 ViewIndex = 0;
	int32 Failures = 0;
	int32 CockpitTries = 0;
	int32 Done = 0;
	double GpuSum = 0.0, ImageSum = 0.0;
	int32 Samples = 0;
	double GpuMs = 0.0, ImageMs = 0.0;
	TArray<FString> GpuLines;
	bool bTaskOk = false;
};
