#include "RacingGameStrict.h"
#include "RacingHostSettings.h"
#include "Misc/Paths.h"

DEFINE_LOG_CATEGORY(LogRacingHost);

FString URacingHostSettings::ResolveProjectPath(const FString& Path)
{
	FString Full = FPaths::IsRelative(Path) ? FPaths::Combine(FPaths::ProjectDir(), Path) : Path;
	Full = FPaths::ConvertRelativePathToFull(Full);
	FPaths::NormalizeFilename(Full);
	FPaths::CollapseRelativeDirectories(Full);
	return Full;
}
