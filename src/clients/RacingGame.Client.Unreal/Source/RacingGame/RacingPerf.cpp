#include "RacingGameStrict.h"
#include "RacingPerf.h"
#include "RacingRenderSettings.h"
#include "RacingCapture.h"
#include "RacingReplayRenderer.h"
#include "rg_host.h"

namespace RacingPerf
{
	int32 Reflex()
	{
		const int32 V = RacingRender::Setting(RG_HOST_RENDER_SETTING_UNREAL_REFLEX);
		return V < 0 ? 1 : V;
	}

	int32 DynamicTargetFps(int32 PresetTargetFps)
	{
		const int32 V = RacingRender::Setting(RG_HOST_RENDER_SETTING_UNREAL_DYNAMIC_RESOLUTION);
		return V < 0 ? PresetTargetFps : V;
	}

	int32 MegaLights(int32 Quality)
	{
		const int32 V = RacingRender::Setting(RG_HOST_RENDER_SETTING_UNREAL_MEGA_LIGHTS);
		return V < 0 ? (Quality >= 2 ? 1 : 0) : V;
	}

	int32 HdrNits()
	{
		const int32 V = RacingRender::Setting(RG_HOST_RENDER_SETTING_UNREAL_HDR);
		return V < 0 ? 0 : V;
	}

	bool IsOffline()
	{
		return RacingCapture::IsRequested() || RacingReplayRender::IsRequested();
	}

	void Apply(int32 Quality, int32 PresetTargetFps, ARacingEnvironment* Env)
	{
		(void)Quality;
		(void)PresetTargetFps;
		(void)Env;
	}
}
