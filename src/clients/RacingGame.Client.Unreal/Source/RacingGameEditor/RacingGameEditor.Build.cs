using UnrealBuildTool;

public class RacingGameEditor : ModuleRules
{
	public RacingGameEditor(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		// Éditeur seulement : construit les ressources Niagara par l'API C++ de NiagaraEditor (commandlet RgBuildNiagara).
		PrivateDependencyModuleNames.AddRange(new string[] { "Core", "CoreUObject", "Engine", "UnrealEd", "Json", "JsonUtilities", "Niagara", "NiagaraEditor", "AssetRegistry" });
	}
}
