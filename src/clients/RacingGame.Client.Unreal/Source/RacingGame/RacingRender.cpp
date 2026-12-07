#include "RacingGameStrict.h"
#include "RacingRender.h"
#include "HAL/IConsoleManager.h"
#include "RHI.h"
#include "RenderUtils.h"

DEFINE_LOG_CATEGORY(LogRacingRender);

namespace RacingRender
{
	namespace
	{
		bool Apply(const TCHAR* Name, float Value, bool bOptional)
		{
			IConsoleVariable* Var = IConsoleManager::Get().FindConsoleVariable(Name);
			if (!Var)
			{
				if (bOptional) { UE_LOG(LogRacingRender, Log, TEXT("RG_RENDER cvar facultative absente : %s"), Name); }
				else { UE_LOG(LogRacingRender, Error, TEXT("RG_RENDER cvar absente : %s"), Name); }
				return false;
			}
			Var->Set(Value, ECVF_SetByCode);
			return true;
		}
	}

	bool SetCVar(const TCHAR* Name, float Value) { return Apply(Name, Value, false); }
	bool SetCVarOptional(const TCHAR* Name, float Value) { return Apply(Name, Value, true); }

	float GetCVar(const TCHAR* Name, float Fallback)
	{
		IConsoleVariable* Var = IConsoleManager::Get().FindConsoleVariable(Name);
		return Var ? Var->GetFloat() : Fallback;
	}

	void LogState()
	{
		const TCHAR* Rhi = GDynamicRHI ? GDynamicRHI->GetName() : TEXT("aucun");
		UE_LOG(LogRacingRender, Log,
			TEXT("RG_RENDER etat rhi=%s gi=%g reflets=%g vsm=%g rt=%d lumen_hwrt=%g nanite=%g aa=%g ecran=%g substrate=%g dlss=%g"),
			Rhi,
			GetCVar(TEXT("r.DynamicGlobalIlluminationMethod"), -1),
			GetCVar(TEXT("r.ReflectionMethod"), -1),
			GetCVar(TEXT("r.Shadow.Virtual.Enable"), -1),
			IsRayTracingEnabled() ? 1 : 0,
			GetCVar(TEXT("r.Lumen.HardwareRayTracing"), -1),
			GetCVar(TEXT("r.Nanite.ProjectEnabled"), -1),
			GetCVar(TEXT("r.AntiAliasingMethod"), -1),
			GetCVar(TEXT("r.ScreenPercentage"), -1),
			GetCVar(TEXT("r.Substrate"), -1),
			GetCVar(TEXT("r.NGX.DLSS.Enable"), -1));
	}
}
