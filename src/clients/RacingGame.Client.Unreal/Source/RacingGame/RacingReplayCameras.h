#pragma once

#include "CoreMinimal.h"
#include "Components/ActorComponent.h"
#include "RacingCapture.h"
#include "RacingHostApi.h"
#include "RacingReplayCameras.generated.h"

class ARacingCarPawn;
class URacingHostSubsystem;

/** Fonctions pures des caméras de rejeu (contrat-rejeu.md, « Caméras de rejeu »). Longueurs en cm, stations en m, repère du moteur. */
namespace RacingReplayCameras
{
	enum class EKind : uint8 { Chase, Onboard, Tv };

	/** Une coupe du plan : la caméra à partir de FromSeconds (temps du rejeu). */
	struct FCut
	{
		double FromSeconds = 0.0;
		EKind Camera = EKind::Tv;
	};

	constexpr double ChaseBackCm = 600.0, ChaseUpCm = 180.0, ChaseLookAheadCm = 200.0, ChaseSmoothSeconds = 0.3;
	constexpr float ChaseFovVerticalDeg = 60.f;
	constexpr float TvSpacingM = 250.f, TvCurvatureProbeM = 10.f;
	constexpr double TvSideCm = 1800.0, TvUpCm = 500.0, TvCarImageFraction = 0.15;
	/** Écart de cap entre les deux sondes (rad, sinus) sous lequel la route est tenue pour droite : poste à gauche. */
	constexpr double TvStraightSine = 1e-3;
	constexpr double TvAlternateSeconds = 8.0, ChaseAlternateSeconds = 6.0, OnboardAlternateSeconds = 6.0;

	/** Caméra à l'instant Seconds : dernière coupe commencée (la première avant elle). Plan vide : TV 8 s, poursuite 6 s, embarquée 6 s. Le plan est trié par FromSeconds. */
	RACINGGAME_API EKind CameraAt(const TArray<FCut>& Plan, double Seconds);

	/** Cap lissé de la poursuite (rad) : ressort à amortissement critique, solution exacte, pulsation 2 / ChaseSmoothSeconds. */
	struct FChaseState
	{
		double YawRad = 0.0, YawRate = 0.0;
		bool bValid = false;
	};
	/** Avance le cap lissé vers TargetYawRad de Dt secondes ; état non valide, Dt négatif ou supérieur à 1 s : cap posé sans lissage. */
	RACINGGAME_API void StepChase(FChaseState& State, double TargetYawRad, double Dt);
	/** Œil 6 m derrière et 1,8 m au-dessus de Car selon Forward (horizontal unitaire), visée 2 m devant Car. */
	RACINGGAME_API RacingCapture::FPose ChasePose(const FVector& Car, const FVector& Forward);

	/** Position d'un poste TV : à 18 m du centre côté extérieur du virage (cap Before -> After), à gauche en ligne droite, 5 m de haut. */
	RACINGGAME_API FVector TvPostLocation(const RacingCapture::FRoadPoint& Here, const FVector& ForwardBefore, const FVector& ForwardAfter);

	/**
	 * Indice du poste le plus proche devant la voiture (postes aux stations Index * 250 m). LapM > 0 : circuit bouclé, la distance
	 * devant se compte modulo LapM ; sinon, au-delà du dernier poste, le dernier. PostCount <= 0 : -1.
	 */
	RACINGGAME_API int32 ActiveTvPost(float CarStationM, int32 PostCount, float LapM);

	/** Champ vertical (deg) qui donne à un objet de CarHeightCm à DistanceCm 15 % de la hauteur de l'image, borné à [1, 90]. */
	RACINGGAME_API float TvFovVerticalDeg(double DistanceCm, double CarHeightCm);

	/** Station (m) de l'échantillon le plus proche (distance 3D) ; Samples[i] est à i * StepM. Vide : 0. */
	RACINGGAME_API float NearestStation(const TArray<FVector>& Samples, float StepM, const FVector& Position);

	/** La ligne de commande porte -rgreplaycams=1. */
	RACINGGAME_API bool IsRequested();
}

/**
 * Caméras d'un rejeu : poursuite, embarquée (vue intérieure de l'hôte) et TV, alternées par un plan daté sur le temps du rejeu.
 * L'hôte est maintenu en vue intérieure ; les autres caméras forcent la pose de la voiture (SetCameraOverride).
 */
UCLASS()
class RACINGGAME_API URacingReplayCameras : public UActorComponent
{
	GENERATED_BODY()

public:
	/** Plan trié par FromSeconds ; vide : alternance par défaut. */
	void SetPlan(const TArray<RacingReplayCameras::FCut>& InPlan) { Plan = InPlan; }

	/** La dernière mise à jour a changé de caméra ou de poste TV. */
	bool CutThisUpdate() const { return bCut; }

	/** À appeler avec l'image de l'hôte, avant ARacingCarPawn::Present. Sans rejeu actif : rien. */
	void Update(ARacingCarPawn& Pawn, URacingHostSubsystem& Host, const rg_frame_view& View);

private:
	/** Relevé de la route (stations et postes TV) par rg_host_road_frame, une fois. */
	bool BuildRoad(URacingHostSubsystem& Host);
	/** « Vue suivante » toutes les 15 images tant que l'hôte n'est pas en vue intérieure (4 essais). */
	void KeepInteriorView(URacingHostSubsystem& Host, const rg_camera_view& Camera);

	TArray<RacingReplayCameras::FCut> Plan;
	TArray<FVector> Samples;
	TArray<FVector> Posts;
	float LapM = 0.f;
	RacingReplayCameras::FChaseState Chase;
	double LastSeconds = 0.0;
	int32 LastKind = -1, LastPost = -1;
	int32 ViewWait = 0, ViewTries = 0;
	bool bRoadBuilt = false, bRoadFailed = false, bCut = false;
};
