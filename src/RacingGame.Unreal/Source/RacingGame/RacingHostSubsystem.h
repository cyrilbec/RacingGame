#pragma once

#include "CoreMinimal.h"
#include "Containers/Queue.h"
#include "Subsystems/GameInstanceSubsystem.h"
#include "RacingHostApi.h"
#include "RacingHostSubsystem.generated.h"

/** Possède l'hôte natif (une instance par partie). Tous les appels viennent du thread du jeu. */
UCLASS()
class RACINGGAME_API URacingHostSubsystem : public UGameInstanceSubsystem
{
	GENERATED_BODY()

public:
	virtual void Deinitialize() override;

	/** Hwnd nul : aucun périphérique exclusif. Rend false (et journalise) en cas d'échec ; la partie continue sans hôte. */
	bool CreateHost(void* Hwnd, bool bAudio);
	bool StartHost();
	/** Rend nullptr si aucun hôte ou en cas d'erreur. Vide le journal de l'hôte et ses événements. */
	const rg_frame_view* TickHost(float Dt);
	const rg_session_info* GetSessionInfo() const { return SessionInfo; }
	void NotifyKey(int32 KeyCode);
	void SetFocused(bool bInFocus);
	bool IsFocused() const { return bFocused; }
	/** Clavier lu par l'hôte (is_key_down) : actif par défaut seulement si une fenêtre existe. À appeler après CreateHost. */
	bool IsKeyboardEnabled() const { return bKeyboardEnabled; }
	void SetKeyboardEnabled(bool bEnabled) { bKeyboardEnabled = bEnabled; }
	/** Idempotent. */
	void DestroyHost();

	bool HasHost() const { return Host != nullptr; }
	bool IsStarted() const { return bStarted; }

private:
	static void HostLog(int32 Level, const char* Message, void* User);
	static int32 HostIsKeyDown(int32 KeyCode, void* User);
	void FlushLog();

	FRacingHostApi Api;
	rg_host* Host = nullptr;
	bool bStarted = false;
	bool bFocused = true;
	bool bKeyboardEnabled = false;
	int64 TickCount = 0;
	const rg_session_info* SessionInfo = nullptr;
	TUniquePtr<rg_frame_view> View;
	// Rappel de journal possible depuis un autre thread : file multi-producteurs, vidée sur le thread du jeu.
	TQueue<TPair<int32, FString>, EQueueMode::Mpsc> LogQueue;
	// Chaînes d'options : valables pendant rg_host_create seulement (copiées par l'hôte).
};
