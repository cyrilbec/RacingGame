using UnrealBuildTool;
using System.Collections.Generic;

public class RacingGameEditorTarget : TargetRules
{
	public RacingGameEditorTarget(TargetInfo Target) : base(Target)
	{
		Type = TargetType.Editor;
		DefaultBuildSettings = BuildSettingsVersion.Latest;
		IncludeOrderVersion = EngineIncludeOrderVersion.Latest;
		ExtraModuleNames.AddRange(new string[] { "RacingGame", "RacingGameEditor" });
	}
}