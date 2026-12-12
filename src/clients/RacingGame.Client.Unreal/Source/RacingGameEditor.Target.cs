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
		if (Target.Platform == UnrealTargetPlatform.Win64)
		{
			PreBuildSteps.Add("powershell -NoProfile -ExecutionPolicy Bypass -File \"$(ProjectDir)\\..\\..\\..\\tools\\unreal\\check-boundary.ps1\"");
		}
	}
}