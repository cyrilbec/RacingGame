#include "RacingReplayCameras.h"
#include "RacingCarPawn.h"
#include "RacingHostSubsystem.h"
#include "RacingRender.h"
#include "Misc/CommandLine.h"
#include "Misc/Parse.h"

namespace
{
	constexpr float SampleStepM = 2.f;
	// Fin de route à moins de 20 m du départ chronométré : circuit bouclé.
	constexpr double LoopClosureCm = 2000.0;
	constexpr int32 InteriorViewIndex = 2, ViewWaitFrames = 15, ViewMaxTries = 4;
	const TCHAR* KindName(RacingReplayCameras::EKind Kind)
	{
		switch (Kind)
		{
		case RacingReplayCameras::EKind::Chase: return TEXT("poursuite");
		case RacingReplayCameras::EKind::Onboard: return TEXT("embarquee");
		default: return TEXT("tv");
		}
	}
}

namespace RacingReplayCameras
{
	EKind CameraAt(const TArray<FCut>& Plan, double Seconds)
	{
		if (Plan.Num() > 0)
		{
			EKind Kind = Plan[0].Camera;
			for (const FCut& Cut : Plan)
				if (Cut.FromSeconds <= Seconds) Kind = Cut.Camera;
			return Kind;
		}
		const double Cycle = TvAlternateSeconds + ChaseAlternateSeconds + OnboardAlternateSeconds;
		const double T = FMath::Fmod(FMath::Max(0.0, Seconds), Cycle);
		if (T < TvAlternateSeconds) return EKind::Tv;
		return T < TvAlternateSeconds + ChaseAlternateSeconds ? EKind::Chase : EKind::Onboard;
	}

	void StepChase(FChaseState& State, double TargetYawRad, double Dt)
	{
		if (!State.bValid || Dt < 0.0 || Dt > 1.0)
		{
			State.YawRad = TargetYawRad;
			State.YawRate = 0.0;
			State.bValid = true;
			return;
		}
		const double Omega = 2.0 / ChaseSmoothSeconds;
		const double Error = FMath::UnwindRadians(State.YawRad - TargetYawRad);
		const double Drive = State.YawRate + Omega * Error;
		const double Decay = FMath::Exp(-Omega * Dt);
		State.YawRad = FMath::UnwindRadians(TargetYawRad + (Error + Drive * Dt) * Decay);
		State.YawRate = (State.YawRate - Omega * Drive * Dt) * Decay;
	}

	RacingCapture::FPose ChasePose(const FVector& Car, const FVector& Forward)
	{
		RacingCapture::FPose Pose;
		Pose.Location = Car - Forward * ChaseBackCm + FVector(0, 0, ChaseUpCm);
		Pose.Rotation = FRotationMatrix::MakeFromX(Car + Forward * ChaseLookAheadCm - Pose.Location).Rotator();
		return Pose;
	}

	FVector TvPostLocation(const RacingCapture::FRoadPoint& Here, const FVector& ForwardBefore, const FVector& ForwardAfter)
	{
		// Repère du moteur (X avant, Y droite) : produit vectoriel positif = virage à droite, extérieur à gauche.
		const double Turn = ForwardBefore.X * ForwardAfter.Y - ForwardBefore.Y * ForwardAfter.X;
		const FVector Left = FVector(Here.Forward.Y, -Here.Forward.X, 0.0).GetSafeNormal();
		const double Side = Turn < -TvStraightSine ? -1.0 : 1.0;
		return Here.Center + Left * (Side * TvSideCm) + FVector(0, 0, TvUpCm);
	}

	int32 ActiveTvPost(float CarStationM, int32 PostCount, float LapM)
	{
		if (PostCount <= 0) return -1;
		int32 Best = PostCount - 1;
		float BestAhead = TNumericLimits<float>::Max();
		for (int32 i = 0; i < PostCount; ++i)
		{
			float Ahead = i * TvSpacingM - CarStationM;
			if (LapM > 0.f) { Ahead = FMath::Fmod(Ahead, LapM); if (Ahead < 0.f) Ahead += LapM; }
			if (Ahead >= 0.f && Ahead < BestAhead) { BestAhead = Ahead; Best = i; }
		}
		return Best;
	}

	float TvFovVerticalDeg(double DistanceCm, double CarHeightCm)
	{
		const double Fov = 2.0 * FMath::Atan(CarHeightCm / (2.0 * TvCarImageFraction * FMath::Max(1.0, DistanceCm)));
		return static_cast<float>(FMath::Clamp(FMath::RadiansToDegrees(Fov), 1.0, 90.0));
	}

	float NearestStation(const TArray<FVector>& Samples, float StepM, const FVector& Position)
	{
		int32 Best = 0;
		double BestSquared = TNumericLimits<double>::Max();
		for (int32 i = 0; i < Samples.Num(); ++i)
		{
			const double Squared = FVector::DistSquared(Samples[i], Position);
			if (Squared < BestSquared) { BestSquared = Squared; Best = i; }
		}
		return Best * StepM;
	}

	bool IsRequested()
	{
		int32 Value = 0;
		return FParse::Value(FCommandLine::Get(), TEXT("-rgreplaycams="), Value) && Value != 0;
	}
}

bool URacingReplayCameras::BuildRoad(URacingHostSubsystem& Host)
{
	using namespace RacingReplayCameras;
	if (bRoadBuilt || bRoadFailed) return bRoadBuilt;
	const rg_session_info* Info = Host.GetSessionInfo();
	const float Length = Info ? Info->stage.road_length_m : 0.f;
	bool bOk = Length > 0.f;
	FVector Center, Forward;
	for (int32 i = 0; bOk && i * SampleStepM <= Length; ++i)
	{
		bOk = Host.RoadFrame(i * SampleStepM, Center, Forward);
		if (bOk) Samples.Add(Center);
	}
	for (int32 i = 0; bOk && i * TvSpacingM < Length; ++i)
	{
		const float Station = i * TvSpacingM;
		RacingCapture::FRoadPoint Here;
		FVector Before, After, Unused;
		bOk = Host.RoadFrame(Station, Here.Center, Here.Forward) && Host.RoadFrame(Station - TvCurvatureProbeM, Unused, Before)
			&& Host.RoadFrame(Station + TvCurvatureProbeM, Unused, After);
		if (bOk) Posts.Add(TvPostLocation(Here, Before, After));
	}
	FVector Start, End;
	if (bOk) bOk = Host.RoadFrame(Info->stage.start_station_m, Start, Forward) && Host.RoadFrame(Length, End, Forward);
	if (!bOk)
	{
		bRoadFailed = true;
		UE_LOG(LogRacingRender, Error, TEXT("RG_REPLAYCAM repere de route indisponible : camera de l'hote"));
		return false;
	}
	// Boucle : la fin de route retombe sur la ligne de départ ; un tour va de cette ligne à la fin.
	LapM = FVector::Dist2D(Start, End) < LoopClosureCm ? Length - Info->stage.start_station_m : 0.f;
	bRoadBuilt = true;
	UE_LOG(LogRacingRender, Log, TEXT("RG_REPLAYCAM route=%.0f m postes=%d tour=%.0f m"), Length, Posts.Num(), LapM);
	return true;
}

void URacingReplayCameras::KeepInteriorView(URacingHostSubsystem& Host, const rg_camera_view& Camera)
{
	if (Camera.view_index == InteriorViewIndex && Camera.free_active == 0) { ViewWait = 0; ViewTries = 0; return; }
	if (ViewTries > ViewMaxTries || ++ViewWait < ViewWaitFrames) return;
	ViewWait = 0;
	if (++ViewTries > ViewMaxTries)
	{
		UE_LOG(LogRacingRender, Warning, TEXT("RG_REPLAYCAM vue interieure non atteinte : l'embarquee garde la vue de l'hote"));
		return;
	}
	Host.SendAction(1);   // HostAction.NextCameraView
}

void URacingReplayCameras::Update(ARacingCarPawn& Pawn, URacingHostSubsystem& Host, const rg_frame_view& View)
{
	using namespace RacingReplayCameras;
	bCut = false;
	if (View.replay.active == 0 || !Pawn.IsBuilt() || !BuildRoad(Host)) return;
	KeepInteriorView(Host, View.camera);

	const FVector Car(View.body.position.x, View.body.position.y, View.body.position.z);
	FQuat Rotation(View.body.rotation.x, View.body.rotation.y, View.body.rotation.z, View.body.rotation.w);
	Rotation.Normalize();
	FVector Forward = Rotation.GetAxisX().GetSafeNormal2D();
	if (Forward.IsZero()) Forward = FVector(FMath::Cos(Chase.YawRad), FMath::Sin(Chase.YawRad), 0.0);

	// Temps du rejeu et non du moteur : même pose pour la même image, quel que soit le temps de rendu.
	const double Seconds = View.replay.simulation_seconds;
	StepChase(Chase, FMath::Atan2(Forward.Y, Forward.X), Seconds - LastSeconds);
	LastSeconds = Seconds;

	const EKind Kind = CameraAt(Plan, Seconds);
	int32 Post = -1;
	float FovDeg = 0.f;
	if (Kind == EKind::Chase)
	{
		const RacingCapture::FPose Pose = ChasePose(Car, FVector(FMath::Cos(Chase.YawRad), FMath::Sin(Chase.YawRad), 0.0));
		FovDeg = ChaseFovVerticalDeg;
		Pawn.SetCameraOverride(Pose.Location, Pose.Rotation, FovDeg);
	}
	else if (Kind == EKind::Tv)
	{
		Post = ActiveTvPost(NearestStation(Samples, SampleStepM, Car), Posts.Num(), LapM);
		if (Posts.IsValidIndex(Post))
		{
			const FVector ToCar = Car - Posts[Post];
			FovDeg = TvFovVerticalDeg(ToCar.Size(), Pawn.GetHeightCm());
			Pawn.SetCameraOverride(Posts[Post], FRotationMatrix::MakeFromX(ToCar).Rotator(), FovDeg);
		}
	}
	else
	{
		Pawn.ClearCameraOverride();
		FovDeg = View.camera.fov_degrees;
	}

	if (static_cast<int32>(Kind) != LastKind || Post != LastPost)
	{
		bCut = true;
		LastKind = static_cast<int32>(Kind);
		LastPost = Post;
		UE_LOG(LogRacingRender, Log, TEXT("RG_REPLAYCAM t=%.2f s pas=%lld camera=%s poste=%d champ=%.1f deg vue_hote=%d voiture=(%.0f, %.0f, %.0f)"), Seconds,
			static_cast<long long>(View.replay.latest_tick), KindName(Kind), Post < 0 ? -1 : static_cast<int32>(Post * TvSpacingM), FovDeg,
			View.camera.view_index, Car.X, Car.Y, Car.Z);
	}
}
