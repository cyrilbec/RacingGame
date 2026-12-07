using System.IO;
using UnrealBuildTool;

public class RacingGame : ModuleRules
{
	public RacingGame(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		PublicDependencyModuleNames.AddRange(new string[] { "Core", "CoreUObject", "Engine", "InputCore", "DeveloperSettings", "Slate", "SlateCore", "ApplicationCore", "Json", "RenderCore", "RHI", "ProceduralMeshComponent", "Niagara" });
		if (Target.bBuildEditor) PrivateDependencyModuleNames.Add("UnrealEd");   // test d'alignement : chargement de la carte

		// Entêtes de l'hôte natif et du banc C++ ; aucune bibliothèque liée : la DLL est chargée à l'exécution.
		PublicIncludePaths.Add(Path.GetFullPath(Path.Combine(ModuleDirectory, "../../../../RacingGame.Host.Native/include")));
		PublicIncludePaths.Add(Path.GetFullPath(Path.Combine(ModuleDirectory, "../../../../../tools/native/bench")));
	}
}