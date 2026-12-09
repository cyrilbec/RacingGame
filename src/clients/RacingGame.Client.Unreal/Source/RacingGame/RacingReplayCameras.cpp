#include "RacingGameStrict.h"
#include "RacingReplayCameras.h"
#include "RacingRender.h"
#include "Misc/CommandLine.h"
#include "Misc/Parse.h"

namespace RacingReplayCameras
{
	bool IsRequested()
	{
		int32 Value = 0;
		return FParse::Value(FCommandLine::Get(), TEXT("-rgreplaycams="), Value) && Value != 0;
	}
}

void URacingReplayCameras::Update(const rg_frame_view& View)
{
	bCut = false;
	if (View.replay.active == 0) { LastShot = -1; return; }
	const int32 Shot = View.camera.replay_shot;
	const FVector Position(View.camera.pose.position.x, View.camera.pose.position.y, View.camera.pose.position.z);
	// Poste TV : pose fixe, un changement de position est un changement de poste.
	bCut = Shot != LastShot || ((Shot == 1 || Shot == 4) && !Position.Equals(LastTvPosition, 0.01));
	if (bCut)
		UE_LOG(LogRacingRender, Log, TEXT("RG_REPLAYCAM t=%.2f s pas=%lld plan=%d champ=%.1f deg vue_hote=%d"), View.replay.simulation_seconds,
			static_cast<long long>(View.replay.latest_tick), Shot, View.camera.fov_degrees, View.camera.view_index);
	LastShot = Shot;
	LastTvPosition = Position;
}
