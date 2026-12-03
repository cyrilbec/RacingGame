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
	FString HostDll = TEXT("../../artifacts/native/bin/RacingGame.Host.Native.dll");

	/** Dossier de contenu partagé (vehicles/, stages/ ...). */
	UPROPERTY(Config, EditAnywhere, Category = "Host")
	FString ContentRoot = TEXT("../RacingGame.Client");

	UPROPERTY(Config, EditAnywhere, Category = "Host")
	FString VehicleId = TEXT("porsche_992_gt3_cup");

	UPROPERTY(Config, EditAnywhere, Category = "Host")
	FString StageId = TEXT("imola_2024");

	/** Réglages et enregistrements de l'hôte : propres à Unreal, jamais le dossier de Godot (coexistence). */
	UPROPERTY(Config, EditAnywhere, Category = "Host")
	FString UserDataDir = TEXT("Saved/RacingHost");

	/** Chemin absolu d'une valeur relative au dossier du .uproject. */
	static FString ResolveProjectPath(const FString& Path);
};
