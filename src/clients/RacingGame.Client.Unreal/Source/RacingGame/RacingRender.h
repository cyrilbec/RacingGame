#pragma once

#include "CoreMinimal.h"

DECLARE_LOG_CATEGORY_EXTERN(LogRacingRender, Log, All);

namespace RacingRender
{
	/** ECVF_SetByCode ; absente : Error « RG_RENDER cvar absente : <nom> », rend false. */
	bool SetCVar(const TCHAR* Name, float Value);
	/** Absente : Log « RG_RENDER cvar facultative absente : <nom> », rend false. */
	bool SetCVarOptional(const TCHAR* Name, float Value);
	/** Absente : Fallback, sans journal. */
	float GetCVar(const TCHAR* Name, float Fallback);
	/** Une ligne « RG_RENDER etat ... ». */
	void LogState();
}
