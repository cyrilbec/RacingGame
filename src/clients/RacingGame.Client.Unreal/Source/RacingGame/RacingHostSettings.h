#pragma once

#include "CoreMinimal.h"
#include "Engine/DeveloperSettings.h"
#include "RacingHostSettings.generated.h"

DECLARE_LOG_CATEGORY_EXTERN(LogRacingHost, Log, All);

/** Clés de DefaultGame.ini, section [/Script/RacingGame.RacingHostSettings]. Chemins relatifs au dossier du .uproject. */
UCLASS(Config = Game, DefaultConfig, meta = (DisplayName = "Racing Host"))
class RACINGGAME_API URacingHostSettings : public UDeveloperSettings
{
	GENERATED_BODY()

public:
	/** DLL NativeAOT de l'hôte. */
	UPROPERTY(Config, EditAnywhere, Category = "Host")
	FString HostDll = TEXT("../../../artifacts/native/bin/RacingGame.Host.Native.dll");

	/** Dossier de contenu partagé (vehicles/, stages/ ...). */
	UPROPERTY(Config, EditAnywhere, Category = "Host")
	FString ContentRoot = TEXT("../../../content");

	/** Vide (défaut) : requête de session (-session= ou dernière partie). Non vide avec StageId : essais et automatisation. */
	UPROPERTY(Config, EditAnywhere, Category = "Host")
	FString VehicleId;

	UPROPERTY(Config, EditAnywhere, Category = "Host")
	FString StageId;

	/** Vide : dossier du moteur Unreal choisi par l'hôte (user_data_dir NULL), jamais celui de Godot. */
	UPROPERTY(Config, EditAnywhere, Category = "Host")
	FString UserDataDir;

	/** Génération d'images DLSS : 0 (aucune), 2, 3 ou 4 (images affichées par image rendue). Surchargé par -rgfg=<n>. */
	UPROPERTY(Config, EditAnywhere, Category = "Rendu", meta = (ClampMin = "0", ClampMax = "4"))
	int32 FrameGeneration = 0;

	/** Chemin absolu d'une valeur relative au dossier du .uproject. */
	static FString ResolveProjectPath(const FString& Path);
};
