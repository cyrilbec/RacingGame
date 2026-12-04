using UnrealBuildTool;
using System.Collections.Generic;

public class RacingGameTarget : TargetRules
{
	public RacingGameTarget(TargetInfo Target) : base(Target)
	{
		Type = TargetType.Game;
		DefaultBuildSettings = BuildSettingsVersion.Latest;
		IncludeOrderVersion = EngineIncludeOrderVersion.Latest;
		ExtraModuleNames.Add("RacingGame");
	}
}