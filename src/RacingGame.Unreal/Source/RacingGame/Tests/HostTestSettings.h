#pragma once

#include "CoreMinimal.h"
#include "../RacingHostSettings.h"
#include "HAL/FileManager.h"
#include "Misc/CommandLine.h"
#include "Misc/Guid.h"
#include "Misc/Paths.h"

#if WITH_DEV_AUTOMATION_TESTS

/** Identifiants et dossier de réglages d'un essai : dossier temporaire (owns_user_data 0 sans fenêtre), réglages d'origine rétablis ensuite. */
struct FScopedHostSettings
{
	FScopedHostSettings(const FString& Vehicle, const FString& Stage, const FString& Session = FString())
	{
		URacingHostSettings* Settings = GetMutableDefault<URacingHostSettings>();
		OldVehicle = Settings->VehicleId;
		OldStage = Settings->StageId;
		OldUserData = Settings->UserDataDir;
		OldCommandLine = FCommandLine::Get();
		TempDir = FPaths::Combine(FPaths::ProjectIntermediateDir(), TEXT("RacingHostTest"), FGuid::NewGuid().ToString());
		IFileManager::Get().MakeDirectory(*TempDir, true);
		Settings->VehicleId = Vehicle;
		Settings->StageId = Stage;
		Settings->UserDataDir = FPaths::Combine(TempDir, TEXT("userdata"));
		if (!Session.IsEmpty())
		{
			FCommandLine::Set(*(OldCommandLine + FString::Printf(TEXT(" -session=\"%s\""), *Session)));
		}
	}

	~FScopedHostSettings()
	{
		URacingHostSettings* Settings = GetMutableDefault<URacingHostSettings>();
		Settings->VehicleId = OldVehicle;
		Settings->StageId = OldStage;
		Settings->UserDataDir = OldUserData;
		FCommandLine::Set(*OldCommandLine);
		IFileManager::Get().DeleteDirectory(*TempDir, false, true);
	}

	FString TempDir;

private:
	FString OldVehicle, OldStage, OldUserData, OldCommandLine;
};

#endif
