#include "RacingGameStrict.h"
#include "RacingHudTexts.h"

namespace
{
	/** Nombre à la française (virgule), comme les formats fr-FR du client Godot. */
	FString FrNumber(const FString& Number)
	{
		FString Result = Number;
		Result.ReplaceInline(TEXT("."), TEXT(","));
		return Result;
	}

	/** Entier affiché d'une valeur finie ; les valeurs absentes ou infinies prennent une clé à part. */
	int32 Shown(float Value, float Scale = 1.f)
	{
		return FMath::IsFinite(Value) ? FMath::RoundToInt(Value * Scale) : MIN_int32;
	}

	/** Dixièmes affichés « 12,3 » à partir d'un entier de dixièmes. */
	FString Tenths(int32 Tenth)
	{
		return FrNumber(FString::Printf(TEXT("%s%d.%d"), Tenth < 0 ? TEXT("-") : TEXT(""), FMath::Abs(Tenth) / 10, FMath::Abs(Tenth) % 10));
	}
}

bool FRacingHudTexts::Stale(FKeyed& Slot, std::initializer_list<int32> Key)
{
	const int32 Count = static_cast<int32>(Key.size());
	check(Count <= KeyMax);
	if (Slot.bValid && Slot.Count == Count)
	{
		bool bSame = true;
		int32 Index = 0;
		for (const int32 Part : Key) bSame &= Slot.Key[Index++] == Part;
		if (bSame) return false;
	}
	int32 Index = 0;
	for (const int32 Part : Key) Slot.Key[Index++] = Part;
	Slot.Count = Count;
	Slot.bValid = true;
	++RebuildCount;
	return true;
}

const FString& FRacingHudTexts::Utf8Bytes(EField Field, const uint8* Items, int32 Capacity)
{
	return Cached(Fields[static_cast<int32>(Field)], Items, Capacity);
}

const FString& FRacingHudTexts::Utf8Indexed(int32 Index, const uint8* Items, int32 Capacity)
{
	if (Index >= Indexed.Num()) Indexed.SetNum(Index + 1);
	return Cached(Indexed[Index], Items, Capacity);
}

const FString& FRacingHudTexts::Cached(FBytes& Slot, const uint8* Items, int32 Capacity)
{
	int32 Length = 0;
	while (Length < Capacity && Items[Length] != 0) ++Length;
	if (Slot.bValid && Slot.Bytes.Num() == Length && FMemory::Memcmp(Slot.Bytes.GetData(), Items, Length) == 0) return Slot.Text;
	Slot.Bytes.SetNumUninitialized(Length);
	FMemory::Memcpy(Slot.Bytes.GetData(), Items, Length);
	const FUTF8ToTCHAR Converted(reinterpret_cast<const ANSICHAR*>(Items), Length);
	Slot.Text = FString(Converted.Length(), Converted.Get());
	Slot.bValid = true;
	++Slot.Version;
	++RebuildCount;
	return Slot.Text;
}

const FString& FRacingHudTexts::StageLine(const rg_utf8_text64& Stage, int32 ClockMinutes)
{
	const FString& Line = Utf8(EField::Stage, Stage.items);
	if (ClockMinutes < 0) return Line;
	if (Stale(StageComposed, { Fields[static_cast<int32>(EField::Stage)].Version, ClockMinutes }))
		StageComposed.Text = Line + FString::Printf(TEXT("  %02d:%02d"), ClockMinutes / 60, ClockMinutes % 60);
	return StageComposed.Text;
}

const FString& FRacingHudTexts::SteeringLine(const rg_hud_view& Hud)
{
	const FString& Steering = Utf8(EField::Steering, Hud.steering.items);
	const FString& Wheels = Utf8(EField::RoadWheels, Hud.road_wheels.items);
	if (Stale(SteeringComposed, { Fields[static_cast<int32>(EField::Steering)].Version, Fields[static_cast<int32>(EField::RoadWheels)].Version }))
		SteeringComposed.Text = Steering + TEXT(" · ") + Wheels;
	return SteeringComposed.Text;
}

const FString& FRacingHudTexts::Aero(const rg_tyres_view& Tyres)
{
	const int32 Count = FMath::Clamp(Tyres.aero_count, 0, 4);
	const float Openings[4] = { Tyres.aero_openings.x, Tyres.aero_openings.y, Tyres.aero_openings.z, Tyres.aero_openings.w };
	int32 Percent[4] = {};
	for (int32 Index = 0; Index < Count; ++Index) Percent[Index] = Shown(Openings[Index], 100.f);
	if (Stale(AeroText, { Count, Percent[0], Percent[1], Percent[2], Percent[3] }))
	{
		AeroText.Text.Reset();
		if (Count > 0)
		{
			AeroText.Text = FString::Printf(TEXT("AÉRO  %d %%"), Percent[0]);
			for (int32 Index = 1; Index < Count; ++Index) AeroText.Text += FString::Printf(TEXT("  ·  %d %%"), Percent[Index]);
		}
	}
	return AeroText.Text;
}

const FString& FRacingHudTexts::Powertrain(const rg_powertrain_view& Power)
{
	const bool bP2p = Power.push_to_pass_present != 0, bHybrid = Power.hybrid_present != 0;
	const int32 Mode = (bP2p ? 1 : 0) | (bHybrid ? 2 : 0) | (Power.push_to_pass_active != 0 ? 4 : 0);
	const int32 Remaining = bP2p ? Shown(Power.push_to_pass_remaining_seconds, 10.f) : 0, Cooldown = bP2p ? Shown(Power.push_to_pass_cooldown_seconds, 10.f) : 0;
	const int32 Charge = bHybrid ? Shown(Power.hybrid_energy01, 100.f) : 0, Kilojoules = bHybrid ? Shown(Power.hybrid_energy_kj) : 0, Kilowatts = bHybrid ? Shown(Power.hybrid_power_kw) : 0;
	// L'attente n'est affichée qu'au-dessus de zéro : un signe de plus dans la clé.
	const int32 Waiting = bP2p && Power.push_to_pass_cooldown_seconds > 0.f ? 1 : 0;
	if (Stale(PowertrainText, { Mode, Remaining, Cooldown, Charge, Kilojoules, Kilowatts, Waiting }))
	{
		PowertrainText.Text.Reset();
		if (bP2p)
		{
			const FString State = Power.push_to_pass_active != 0 ? FString(TEXT("ACTIF"))
				: Waiting != 0 ? FString(TEXT("attente ")) + Tenths(Cooldown) + TEXT(" s") : FString(TEXT("prêt"));
			PowertrainText.Text = FString(TEXT("P2P  ")) + Tenths(Remaining) + TEXT(" s · ") + State;
		}
		if (bHybrid)
		{
			if (!PowertrainText.Text.IsEmpty()) PowertrainText.Text += TEXT("   ");
			PowertrainText.Text += FString::Printf(TEXT("CHARGE  %d %% (%d kJ) · %+d kW"), Charge, Kilojoules, Kilowatts);
		}
	}
	return PowertrainText.Text;
}

const FString& FRacingHudTexts::TyreTemperature(int32 Wheel, float Mean)
{
	FKeyed& Slot = Temperatures[Wheel & 3];
	if (Stale(Slot, { Shown(Mean) }))
		Slot.Text = FMath::IsFinite(Mean) ? FString::Printf(TEXT("%d°"), Shown(Mean)) : FString(TEXT("—°"));
	return Slot.Text;
}

const FString& FRacingHudTexts::TyreWear(int32 Wheel, float Wear01, float FlatMm, bool& bShowFlat)
{
	FKeyed& Slot = Wears[Wheel & 3];
	bShowFlat = FlatMm > 0.1f;
	const int32 Percent = Shown(Wear01, 100.f), Flat = bShowFlat ? Shown(FlatMm, 10.f) : -1;
	if (Stale(Slot, { Percent, Flat }))
	{
		Slot.Text = FMath::IsFinite(Wear01) ? FString::Printf(TEXT("%d%%"), Percent) : FString(TEXT("—%"));
		if (bShowFlat) Slot.Text += TEXT(" · plat ") + Tenths(Flat);
	}
	return Slot.Text;
}

const FString& FRacingHudTexts::OptimalWindows(bool bFront, bool bRear, const float Optimal[4])
{
	if (Stale(OptimalText, { bFront ? 1 : 0, bFront ? Shown(Optimal[0]) : 0, bFront ? Shown(Optimal[1]) : 0, bRear ? 1 : 0, bRear ? Shown(Optimal[2]) : 0, bRear ? Shown(Optimal[3]) : 0 }))
	{
		const FString Front = bFront ? FString::Printf(TEXT("%d–%d"), Shown(Optimal[0]), Shown(Optimal[1])) : FString(TEXT("—"));
		const FString Rear = bRear ? FString::Printf(TEXT("%d–%d"), Shown(Optimal[2]), Shown(Optimal[3])) : FString(TEXT("—"));
		OptimalText.Text = FString::Printf(TEXT("AV %s · AR %s °C"), *Front, *Rear);
	}
	return OptimalText.Text;
}

const FString& FRacingHudTexts::Pause(int32 PauseState, float ResumeCountdown)
{
	// 0 course, 1 pause, 2 reprise (décompte), 3 pause dans le launcher.
	const int32 Countdown = PauseState == 2 ? FMath::CeilToInt(ResumeCountdown) : 0;
	if (Stale(PauseText, { PauseState, Countdown }))
	{
		switch (PauseState)
		{
		case 1: PauseText.Text = TEXT("Pause — Échap : reprendre · Maj+Échap : quitter"); break;
		case 2: PauseText.Text = FString::Printf(TEXT("Reprise dans %d"), Countdown); break;
		case 3: PauseText.Text = TEXT("Pause — réglages dans le launcher"); break;
		default: PauseText.Text.Reset(); break;
		}
	}
	return PauseText.Text;
}
