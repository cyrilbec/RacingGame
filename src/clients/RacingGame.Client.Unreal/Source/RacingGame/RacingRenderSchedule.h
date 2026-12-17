#pragma once

#include "CoreMinimal.h"
#include "rg_host.h"

namespace RacingRender
{
	/** Planning de rafraichissement decide par l'hote (rg_frame_view.render_schedule, version 26) : lu une fois par image, jamais recalcule ici. */
	void PresentSchedule(const rg_render_schedule_view& Schedule);
	/** Les retroviseurs peuvent etre redessines cette image. */
	bool MirrorsDue();
	/** Images publiees depuis l'ouverture de la seance ou le dernier Reset. */
	uint32 Frame();
}
