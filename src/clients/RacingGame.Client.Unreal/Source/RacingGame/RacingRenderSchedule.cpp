#include "RacingGameStrict.h"
#include "RacingRenderSchedule.h"

namespace RacingRender
{
	namespace
	{
		uint32 GFrame = 0;
		bool GMirrorsDue = true;
	}

	void PresentSchedule(const rg_render_schedule_view& Schedule)
	{
		GFrame = Schedule.frame;
		GMirrorsDue = Schedule.mirrors_due != 0;
	}

	bool MirrorsDue() { return GMirrorsDue; }

	uint32 Frame() { return GFrame; }
}
