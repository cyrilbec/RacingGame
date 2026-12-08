#include "RacingGameStrict.h"
#include "RacingGroundLook.h"
#include "RacingRender.h"
#include "RacingRenderQuality.h"
#include "Materials/MaterialInterface.h"
#include "rg_host.h"

namespace RacingRender
{
	namespace
	{
		int32 GScannedValue = -1;
	}

	void ApplyGroundLook(int32 Setting, int32 Value)
	{
		if (Setting == RG_HOST_RENDER_SETTING_UNREAL_SCANNED_SURFACES) GScannedValue = Value;
	}

	bool ScannedSurfacesActive()
	{
		return GScannedValue >= 0 ? GScannedValue > 0 : CurrentQuality() >= 1;
	}

	FString GroundSourcePath(const FString& SourcePath)
	{
		return ScannedSurfacesActive() ? SourcePath + TEXT("_Scan") : SourcePath;
	}

	UMaterialInterface* ChooseGroundMaterial(UMaterialInterface* Source)
	{
		if (!Source || !ScannedSurfacesActive()) return Source;
		// Chemin d'objet : /Game/.../Nom.Nom ; le jumeau est Nom_Scan.Nom_Scan dans le même paquet de dossier.
		FString Package, Name;
		if (!Source->GetPathName().Split(TEXT("."), &Package, &Name) || Name.EndsWith(TEXT("_Scan"))) return Source;
		const FString Twin = Package + TEXT("_Scan.") + Name + TEXT("_Scan");
		UMaterialInterface* Found = LoadObject<UMaterialInterface>(nullptr, *Twin, nullptr, LOAD_NoWarn | LOAD_Quiet);
		return Found ? Found : Source;
	}
}
