#include "RacingGameStrict.h"
#include "RacingKeyboard.h"

#include "Windows/AllowWindowsPlatformTypes.h"
THIRD_PARTY_INCLUDES_START
#include "rg_win_keys.h"
THIRD_PARTY_INCLUDES_END
#include "Windows/HideWindowsPlatformTypes.h"

namespace RacingKeyboard
{
	namespace
	{
		// Codes virtuels des positions physiques, calculés une fois puis à chaque changement de disposition (vérifié une fois par seconde).
		int32 CachedVk[UE_ARRAY_COUNT(rg_win_key_table)];
		HKL CachedLayout = nullptr;
		double LastCheckSeconds = -1.0;
		bool bCacheValid = false;

		void RefreshIfLayoutChanged()
		{
			const double Now = FPlatformTime::Seconds();
			if (bCacheValid && Now - LastCheckSeconds < 1.0) return;
			LastCheckSeconds = Now;
			const HKL Layout = ::GetKeyboardLayout(0);
			if (bCacheValid && Layout == CachedLayout) return;
			CachedLayout = Layout;
			for (int32 i = 0; i < UE_ARRAY_COUNT(CachedVk); ++i) CachedVk[i] = rg_win_vk_at(i);
			bCacheValid = true;
		}
	}

	bool IsKeyDown(int32 RgKey)
	{
		RefreshIfLayoutChanged();
		for (int32 i = 0; i < UE_ARRAY_COUNT(CachedVk); ++i)
		{
			if (rg_win_key_table[i].rg == RgKey)
			{
				return CachedVk[i] != 0 && (::GetAsyncKeyState(CachedVk[i]) & 0x8000) != 0;
			}
		}
		return false;
	}

	void PollPressed(TBitArray<>& PreviousState, TFunctionRef<void(int32)> OnPressed)
	{
		constexpr int32 Count = UE_ARRAY_COUNT(rg_win_key_table);
		RefreshIfLayoutChanged();
		if (PreviousState.Num() != Count) PreviousState.Init(false, Count);
		for (int32 i = 0; i < Count; ++i)
		{
			const int32 Vk = CachedVk[i];   // position physique dans la disposition active
			const bool bDown = Vk != 0 && (::GetAsyncKeyState(Vk) & 0x8000) != 0;
			if (bDown && !PreviousState[i]) OnPressed(rg_win_key_table[i].rg);
			PreviousState[i] = bDown;
		}
	}
}
