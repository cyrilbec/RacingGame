#pragma once

#include "CoreMinimal.h"

/** Clavier Windows pour l'hôte : table VK -> RG_KEY_* de tools/native/bench/rg_win_keys.h (isolée ici pour les entêtes Windows). */
namespace RacingKeyboard
{
	/** Touche RG_KEY_* maintenue (GetAsyncKeyState) ; 0 si inconnue ou relâchée. */
	bool IsKeyDown(int32 RgKey);

	/** Appelle OnPressed(RG_KEY_*) pour chaque touche passée de relâchée à appuyée depuis le dernier appel. */
	void PollPressed(TBitArray<>& PreviousState, TFunctionRef<void(int32)> OnPressed);
}
