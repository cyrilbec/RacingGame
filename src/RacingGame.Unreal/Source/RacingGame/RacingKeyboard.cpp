#include "RacingKeyboard.h"

#include "Windows/AllowWindowsPlatformTypes.h"
THIRD_PARTY_INCLUDES_START
#include "rg_win_keys.h"
THIRD_PARTY_INCLUDES_END
#include "Windows/HideWindowsPlatformTypes.h"

namespace RacingKeyboard
{
	bool IsKeyDown(int32 RgKey)
	{
		const int Vk = rg_win_vk_from_key(RgKey);
		return Vk != 0 && (::GetAsyncKeyState(Vk) & 0x8000) != 0;
	}

	void PollPressed(TBitArray<>& PreviousState, TFunctionRef<void(int32)> OnPressed)
	{
		constexpr int32 Count = UE_ARRAY_COUNT(rg_win_key_table);
		if (PreviousState.Num() != Count) PreviousState.Init(false, Count);
		for (int32 i = 0; i < Count; ++i)
		{
			const int Vk = rg_win_vk_at(i);   // position physique dans la disposition active
			const bool bDown = Vk != 0 && (::GetAsyncKeyState(Vk) & 0x8000) != 0;
			if (bDown && !PreviousState[i]) OnPressed(rg_win_key_table[i].rg);
			PreviousState[i] = bDown;
		}
	}
}
