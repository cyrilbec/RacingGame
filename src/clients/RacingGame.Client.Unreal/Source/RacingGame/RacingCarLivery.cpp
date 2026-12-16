#include "RacingGameStrict.h"
#include "RacingCarLivery.h"
#include "RacingHostSettings.h"
#include "Components/MeshComponent.h"
#include "Engine/Texture2D.h"
#include "Materials/MaterialInstanceDynamic.h"
#include <cstddef>

int32 RacingCarLivery::Apply(UObject* Outer, const TArray<USceneComponent*>& Nodes, const RacingVehicleScene::FScene& Scene, const FString& VehicleId, const rg_vehicle_visual_info* Visual)
{
	const bool bField = Visual && Visual->struct_size >= offsetof(rg_vehicle_visual_info, livery_id) + sizeof(Visual->livery_id);
	if (!Scene.Liveries.bValid || !bField || !Visual->livery_id || !*Visual->livery_id) return 0;
	const FString Selected = UTF8_TO_TCHAR(Visual->livery_id);
	if (Selected == Scene.Liveries.Default) return 0;
	if (!Scene.Liveries.Ids.Contains(Selected))
	{
		UE_LOG(LogRacingHost, Warning, TEXT("RG_LIVERY %s : livree '%s' absente de la description, livree du modele conservee"), *VehicleId, *Selected);
		return 0;
	}
	const FString Path = FString::Printf(TEXT("/Game/Imported/Vehicles/%s/Liveries/%s.%s"), *VehicleId, *Selected, *Selected);
	UTexture2D* Texture = LoadObject<UTexture2D>(nullptr, *Path);
	if (!Texture)
	{
		UE_LOG(LogRacingHost, Warning, TEXT("RG_LIVERY %s : texture '%s' introuvable (import des livrees : tools/unreal/prepare.ps1), livree du modele conservee"), *VehicleId, *Path);
		return 0;
	}
	// Paramètres de texture de base : maître glTF d'Interchange (BaseColorMap, poids BaseColorMapWeight), puis maîtres du jeu (BaseColorTexture).
	static const FName ColorNames[] = { FName(TEXT("BaseColorMap")), FName(TEXT("BaseColorTexture")) };
	static const FName WeightName(TEXT("BaseColorMapWeight"));
	TMap<UMaterialInterface*, UMaterialInstanceDynamic*> Instances;
	int32 Changed = 0;
	for (USceneComponent* Node : Nodes)
	{
		UMeshComponent* Mesh = Cast<UMeshComponent>(Node);
		if (!Mesh) continue;
		for (int32 Slot = 0; Slot < Mesh->GetNumMaterials(); ++Slot)
		{
			UMaterialInterface* Source = Mesh->GetMaterial(Slot);
			if (!Source) continue;
			UMaterialInstanceDynamic* Existing = Cast<UMaterialInstanceDynamic>(Source);
			const UMaterialInterface* Named = Existing && Existing->Parent ? Existing->Parent.Get() : Source;
			if (Named->GetName() != Scene.Liveries.Material) continue;
			UMaterialInstanceDynamic*& Instance = Instances.FindOrAdd(Source);
			if (!Instance)
			{
				Instance = Existing ? Existing : UMaterialInstanceDynamic::Create(Source, Outer);
				UTexture* Current = nullptr;
				bool bSet = false;
				for (const FName& Name : ColorNames)
					if (Instance->GetTextureParameterValue(FMaterialParameterInfo(Name), Current))
					{
						Instance->SetTextureParameterValue(Name, Texture);
						bSet = true;
						break;
					}
				float Weight = 0.f;
				if (bSet && Instance->GetScalarParameterValue(FMaterialParameterInfo(WeightName), Weight)) Instance->SetScalarParameterValue(WeightName, 1.f);
				if (!bSet) UE_LOG(LogRacingHost, Warning, TEXT("RG_LIVERY %s : le materiau '%s' n'expose aucun parametre de texture de base"), *VehicleId, *Scene.Liveries.Material);
			}
			Mesh->SetMaterial(Slot, Instance);
			++Changed;
		}
	}
	UE_LOG(LogRacingHost, Log, TEXT("RG_LIVERY %s : livree %s sur %d emplacements du materiau %s"), *VehicleId, *Selected, Changed, *Scene.Liveries.Material);
	return Changed;
}
