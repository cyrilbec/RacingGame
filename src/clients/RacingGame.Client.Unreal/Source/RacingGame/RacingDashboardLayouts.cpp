// Portages de Gt3DashboardScreen.cs et LapTimerDashboardScreen.cs (Godot) : mêmes positions, tailles et couleurs.
#include "RacingDashboardScreen.h"

namespace
{
	using EAlign = FRacingDashPainter::EAlign;

	const FLinearColor InkWhite(0.95f, 0.97f, 1.f);
	const FLinearColor InkGreen(0.18f, 0.9f, 0.4f);
	const FLinearColor InkRed(1.f, 0.2f, 0.12f);
	const FLinearColor InkBlue(0.25f, 0.6f, 1.f);
	const FLinearColor InkCyan(0.3f, 0.9f, 0.95f);
	const FLinearColor InkLabel(0.62f, 0.67f, 0.74f);
	const FLinearColor SlotFill(0.08f, 0.1f, 0.13f);
	const FLinearColor PitGreen(0.02f, 0.38f, 0.12f);
	const FLinearColor PitRed(0.5f, 0.02f, 0.02f);
	const FLinearColor NoticeBlue(0.08f, 0.32f, 0.85f);
	const FString NoValue(TEXT("—"));

	constexpr float Gt3Margin = 10.f;
	constexpr float Gt3LeftWidth = 250.f;
	constexpr float Gt3RightWidth = 250.f;
	constexpr float Gt3RowHeight = 34.f;
	constexpr double Gt3BiasBarSeconds = 3.0;

	FString GearText(int32 Gear) { return Gear < 0 ? FString(TEXT("R")) : Gear == 0 ? FString(TEXT("N")) : FString::FromInt(Gear); }

	/** Mise en page « gt3 » : colonnes moteur, carburant et aides à gauche, vitesse, rapport et pneus au centre, tour et répartition à droite. */
	class FGt3Layout final : public FRacingDashLayout
	{
	public:
		using FRacingDashLayout::FRacingDashLayout;

	protected:
		virtual void OnPresented() override
		{
			if (const TOptional<float> Bias = Signal(ERacingSignal::BrakeBiasFrontPercent))
			{
				if (LastBias.IsSet() && FMath::Abs(*Bias - *LastBias) > 0.001f) BiasBarUntil = Clock + Gt3BiasBarSeconds;
				LastBias = Bias;
			}
			// Carburant consommé depuis les stands : le plus haut niveau vu, que relèvent un plein ou une remise à zéro.
			if (const TOptional<float> Fuel = Signal(ERacingSignal::FuelKg))
				if (!FuelReferenceKg.IsSet() || *Fuel > *FuelReferenceKg + 0.05f) FuelReferenceKg = Fuel;
			if (StageFinished() && !bWasFinished)
			{
				LastRunSeconds = Data.Stage.elapsed_seconds;
				LastRunFuelKg = FuelUsedKg();
			}
			bWasFinished = StageFinished();
		}

		virtual void DrawLayout(FRacingDashPainter& P) override
		{
			if (Active(ERacingSignal::PitLimiter))
			{
				DrawPitOverlay(P);
				return;
			}
			DrawLeft(P, Gt3Margin, Gt3Margin, Gt3LeftWidth);
			DrawCenter(P, Gt3Margin * 2 + Gt3LeftWidth, Gt3Margin, P.Width - Gt3LeftWidth - Gt3RightWidth - Gt3Margin * 4, P.Height - 2 * Gt3Margin);
			const float RightX = P.Width - Gt3RightWidth - Gt3Margin, RightEnd = P.Height - Gt3Margin;
			DrawRight(P, RightX, Gt3Margin, Gt3RightWidth, RightEnd);
			if (Active(ERacingSignal::LowFuel)) DrawLowFuel(P, RightX, Gt3RightWidth, RightEnd);
		}

		/** Valeur changée par le pilote : cadre bleu à droite. */
		virtual void DrawNotice(FRacingDashPainter& P) override
		{
			const float X = P.Width - Gt3RightWidth - Gt3Margin, Y = 120.f, W = Gt3RightWidth, H = 150.f;
			P.Rect(X, Y, W, H, NoticeBlue);
			P.Outline(X, Y, W, H, FLinearColor(1.f, 1.f, 1.f, 0.8f), 3.f);
			P.MultilineCentered(Notice, X + W * 0.5f, Y + 62.f, W - 16.f, 32.f, 3, InkWhite);
		}

	private:
		void DrawLeft(FRacingDashPainter& P, float X, float Y, float W)
		{
			const FString Shown = CurrentPage();
			const bool bQual = Shown == TEXT("qual");
			FString Labels[11] = { TEXT("MAP"), TEXT("AC"), TEXT("THR"), TEXT("FC1"), TEXT(""), TEXT(""), TEXT(""), TEXT(""),
				TEXT("TC-LA"), TEXT("TC-LO"), TEXT("ABS") };
			FString Values[11] = { Whole(ERacingSignal::EngineMap), TEXT("0"), Whole(ERacingSignal::ThrottleShape), TEXT("0"), TEXT(""), TEXT(""),
				TEXT(""), TEXT(""), Whole(ERacingSignal::TcLevel), Whole(ERacingSignal::TcLevel), Whole(ERacingSignal::AbsLevel) };
			FLinearColor Colors[11];
			for (FLinearColor& Color : Colors) Color = InkWhite;
			if (Shown == TEXT("race2"))
			{
				Labels[4] = TEXT("FUEL USED"); Labels[5] = TEXT("FUEL P. LAP"); Labels[6] = TEXT("FUEL PRESS"); Labels[7] = TEXT("FUEL LEVEL");
				Values[4] = Liters(FuelUsedKg());
				Values[5] = LastRunFuelKg.IsSet() ? Liters(*LastRunFuelKg) : NoValue;
				Values[6] = NoValue;
				Values[7] = Signal(ERacingSignal::FuelKg).IsSet() ? Liters(SignalOr0(ERacingSignal::FuelKg)) : NoValue;
				if (Active(ERacingSignal::LowFuel)) Colors[7] = InkRed;
			}
			else if (!bQual)
			{
				Labels[4] = TEXT("OIL TEMP"); Labels[5] = TEXT("OIL PRESS"); Labels[6] = TEXT("WATER TEMP"); Labels[7] = TEXT("WATER PRESS");
				Values[4] = Temperature(ERacingSignal::OilTempC); Values[5] = NoValue;
				Values[6] = Temperature(ERacingSignal::WaterTempC); Values[7] = NoValue;
				if (Active(ERacingSignal::EngineAlarm) && Blink(3.f)) Colors[4] = Colors[6] = InkRed;
			}
			for (int32 i = 0; i < 11; ++i)
			{
				if (bQual && i >= 4 && i <= 7) continue;
				Row(P, Labels[i], Values[i], X, Y + i * (Gt3RowHeight + 0.2f), W, Gt3RowHeight - 3.f, Colors[i]);
			}
			if (bQual)
			{
				const float Top = Y + 4 * (Gt3RowHeight + 0.2f);
				P.Rect(X, Top, W, 4 * Gt3RowHeight - 3.f, SlotFill);
				P.Text(TEXT("LAPTIME"), X + 10.f, Top + 28.f, 18.f, InkLabel);
				P.Text(LapTimeText(), X + W * 0.5f, Top + 96.f, 36.f, InkWhite, EAlign::Center);
			}
		}

		/** Temps de la spéciale pendant le chrono (et final) ; sinon le passage précédent. */
		FString LapTimeText() const
		{
			if (StageRunning() || StageFinished()) return FormatTime(Data.Stage.elapsed_seconds);
			return LastRunSeconds.IsSet() ? FormatTime(*LastRunSeconds) : NoValue;
		}

		void DrawCenter(FRacingDashPainter& P, float X, float Y, float W, float H)
		{
			const float Cx = X + W * 0.5f;
			P.Text(FString::FromInt(FMath::RoundToInt(SignalOr0(ERacingSignal::SpeedKph))), Cx - 20.f, 100.f, 96.f, InkWhite, EAlign::Center);
			P.Text(TEXT("km/h"), Cx + 92.f, 100.f, 22.f, InkLabel);
			const FLinearColor GearColor = Active(ERacingSignal::RevLimiter) && Blink(8.f) ? InkRed : InkWhite;
			P.Text(GearText(static_cast<int32>(SignalOr0(ERacingSignal::Gear))), Cx, 268.f, 205.f, GearColor, EAlign::Center);
			DrawTyreBox(P, X + 40.f, Y + H - 100.f, W - 80.f, 100.f);
		}

		void DrawRight(FRacingDashPainter& P, float X, float Y, float W, float End)
		{
			const TOptional<double> Delta = StageDelta();
			if (CurrentPage() == TEXT("qual"))
			{
				DrawSplit(P, X, Y, W, 160.f);
				Row(P, TEXT("LAP"), TEXT("1"), X, Y + 168.f, W, 50.f, InkWhite, 30.f);
			}
			else
			{
				Row(P, TEXT("LAP"), TEXT("1"), X, Y, W, 50.f, InkWhite, 30.f);
				Row(P, TEXT("LAPTIME"), LapTimeText(), X, Y + 54.f, W, 50.f, InkWhite, 30.f);
				Row(P, TEXT("TIME DIFF"), Delta.IsSet() ? FormatSplit(*Delta) : NoValue, X, Y + 108.f, W, 50.f,
					Delta.IsSet() ? (*Delta <= 0.0 ? InkGreen : InkRed) : InkWhite, 30.f);
				const TOptional<double> Best = StageBest();
				Row(P, TEXT("PRED. TIME"), Best.IsSet() && Delta.IsSet() && StageRunning() ? FormatTime(*Best + *Delta) : NoValue,
					X, Y + 162.f, W, 50.f, InkWhite, 30.f);
			}
			DrawBrakeBias(P, X, End - 140.f, W, 140.f);
		}

		void DrawSplit(FRacingDashPainter& P, float X, float Y, float W, float H)
		{
			const TOptional<double> Delta = StageDelta();
			P.Rect(X, Y, W, H, SlotFill);
			P.Text(TEXT("TIME DIFF"), X + 10.f, Y + 26.f, 18.f, InkLabel);
			P.Text(Delta.IsSet() ? FormatSplit(*Delta) : NoValue, X + W * 0.5f, Y + 92.f, 54.f,
				Delta.IsSet() ? (*Delta <= 0.0 ? InkGreen : InkRed) : InkWhite, EAlign::Center);
			// Barre d'écart : au milieu le meilleur tour, plus vite à gauche (vert), plus lent à droite (rouge) ; une seconde au bord.
			const float BarX = X + 12.f, BarY = Y + H - 38.f, BarW = W - 24.f, BarH = 16.f, Middle = BarX + BarW * 0.5f;
			P.Rect(BarX, BarY, BarW, BarH, FLinearColor(1.f, 1.f, 1.f, 0.1f));
			if (Delta.IsSet())
			{
				const float Length = FMath::Clamp(static_cast<float>(FMath::Abs(*Delta)), 0.f, 1.f) * BarW * 0.5f;
				P.Rect(*Delta <= 0.0 ? Middle - Length : Middle, BarY, Length, BarH, *Delta <= 0.0 ? InkGreen : InkRed);
			}
			P.Rect(Middle - 1.5f, BarY - 4.f, 3.f, BarH + 8.f, InkWhite);
		}

		void DrawBrakeBias(FRacingDashPainter& P, float X, float Y, float W, float H)
		{
			P.Rect(X, Y, W, H, SlotFill);
			P.Text(TEXT("BRAKE BIAS"), X + 10.f, Y + 26.f, 18.f, InkLabel);
			// Le manuel donne la répartition en écart à 50 %.
			const TOptional<float> Bias = Signal(ERacingSignal::BrakeBiasFrontPercent);
			P.Text(Bias.IsSet() ? FString::Printf(TEXT("%.2f"), *Bias - 50.f) : NoValue, X + W * 0.5f, Y + 76.f, 48.f, InkWhite, EAlign::Center);
			if (Clock < BiasBarUntil && Bias.IsSet())
			{
				// Barre de l'arrière vers l'avant, écarts de 0 à 25 points.
				P.Rect(X + 12.f, Y + H - 38.f, W - 24.f, 16.f, FLinearColor(1.f, 1.f, 1.f, 0.1f));
				P.Rect(X + 12.f, Y + H - 38.f, (W - 24.f) * FMath::Clamp((*Bias - 50.f) / 25.f, 0.f, 1.f), 16.f, InkCyan);
			}
		}

		void DrawTyreBox(FRacingDashPainter& P, float X, float Y, float W, float H)
		{
			P.Rect(X, Y, W, H, SlotFill);
			P.Outline(X, Y, W, H, FLinearColor(InkLabel.R, InkLabel.G, InkLabel.B, 0.5f), 2.f);
			P.Text(TEXT("kPa"), X + W * 0.5f, Y + 16.f, 14.f, InkLabel, EAlign::Center);
			const uint8 Presence = Data.Tyres.presence;
			const rg_vec4& Temperatures = Data.Tyres.temperature_c;
			const rg_vec4& Pressures = Data.Tyres.pressure_bar;
			const rg_vec4& Window = Data.Tyres.optimal_temperature_c;
			const float Temp[4] = { Temperatures.x, Temperatures.y, Temperatures.z, Temperatures.w };
			const float Pressure[4] = { Pressures.x, Pressures.y, Pressures.z, Pressures.w };
			for (int32 Wheel = 0; Wheel < 4; ++Wheel)
			{
				const bool bLeft = Wheel % 2 == 0, bTop = Wheel < 2;
				const bool bTemp = (Presence & 1) != 0, bPressure = (Presence & (1 << 1)) != 0, bWindow = (Presence & (1 << 4)) != 0;
				FLinearColor Color = InkWhite;
				if (bTemp && bWindow)
					Color = Temp[Wheel] < (bTop ? Window.x : Window.z) ? InkBlue : Temp[Wheel] > (bTop ? Window.y : Window.w) ? InkRed : InkGreen;
				P.Text(bTemp ? FString::Printf(TEXT("%.0f°"), Temp[Wheel]) : NoValue, bLeft ? X + 10.f : X + W - 10.f,
					bTop ? Y + 28.f : Y + H - 12.f, 24.f, Color, bLeft ? EAlign::Left : EAlign::Right);
				P.Text(bPressure ? FString::Printf(TEXT("%.0f"), Pressure[Wheel] * 100.f) : NoValue, X + W * 0.5f + (bLeft ? -58.f : 58.f),
					bTop ? Y + 48.f : Y + H - 22.f, 26.f, InkWhite, EAlign::Center);
			}
		}

		void DrawPitOverlay(FRacingDashPainter& P)
		{
			P.Rect(0.f, 0.f, P.Width, P.Height, Active(ERacingSignal::PitSpeeding) ? PitRed : PitGreen);
			const float Cx = P.Width * 0.5f;
			// Limiteur engagé : l'indicateur du haut montre le régime à la place de la vitesse.
			P.Text(FString::Printf(TEXT("%d tr/min"), FMath::RoundToInt(SignalOr0(ERacingSignal::Rpm))), Cx, 56.f, 40.f, InkWhite, EAlign::Center);
			P.Text(GearText(static_cast<int32>(SignalOr0(ERacingSignal::Gear))), Cx, 290.f, 250.f, InkWhite, EAlign::Center);
			P.Text(FString::FromInt(FMath::RoundToInt(SignalOr0(ERacingSignal::SpeedKph))), 190.f, 200.f, 120.f, InkWhite, EAlign::Center);
			P.Text(TEXT("km/h"), 190.f, 240.f, 26.f, InkWhite, EAlign::Center);
			P.Text(FString::Printf(TEXT("%.0f"), Limits.PitLimitKph), P.Width - 190.f, 200.f, 120.f, InkWhite, EAlign::Center);
			P.Text(TEXT("PIT LIMIT"), P.Width - 190.f, 240.f, 26.f, InkWhite, EAlign::Center);
		}

		void DrawLowFuel(FRacingDashPainter& P, float X, float W, float End)
		{
			const float Y = End - 140.f;
			P.Rect(X, Y, W, 140.f, InkRed);
			P.Text(TEXT("LOW FUEL"), X + W * 0.5f, Y + 58.f, 38.f, InkWhite, EAlign::Center);
			if (const TOptional<float> Fuel = Signal(ERacingSignal::FuelKg))
				P.Text(Liters(*Fuel), X + W * 0.5f, Y + 112.f, 44.f, InkWhite, EAlign::Center);
		}

		void Row(FRacingDashPainter& P, const FString& Name, const FString& Value, float X, float Y, float W, float H, const FLinearColor& Color,
			float ValueSize = 24.f)
		{
			P.Rect(X, Y, W, H, SlotFill);
			if (H > 40.f)
			{
				P.Text(Name, X + 10.f, Y + 17.f, 15.f, InkLabel);
				P.Text(Value, X + W - 10.f, Y + H - 8.f, ValueSize - 4.f, Color, EAlign::Right);
			}
			else
			{
				P.Text(Name, X + 10.f, Y + H * 0.7f, 17.f, InkLabel);
				P.Text(Value, X + W - 10.f, Y + H * 0.78f, ValueSize, Color, EAlign::Right);
			}
		}

		FString Whole(ERacingSignal Id) const
		{
			const TOptional<float> Value = Signal(Id);
			return Value.IsSet() ? FString::FromInt(static_cast<int32>(*Value)) : NoValue;
		}

		FString Temperature(ERacingSignal Id) const
		{
			const TOptional<float> Value = Signal(Id);
			return Value.IsSet() ? FString::Printf(TEXT("%.0f°"), *Value) : NoValue;
		}

		FString Liters(float Kg) const
		{
			return Limits.FuelDensityKgPerLiter > 0.f ? FString::Printf(TEXT("%.1f L"), Kg / Limits.FuelDensityKgPerLiter) : NoValue;
		}

		float FuelUsedKg() const
		{
			const TOptional<float> Fuel = Signal(ERacingSignal::FuelKg);
			return Fuel.IsSet() && FuelReferenceKg.IsSet() ? FMath::Max(0.f, *FuelReferenceKg - *Fuel) : 0.f;
		}

		TOptional<float> LastBias, FuelReferenceKg, LastRunFuelKg;
		TOptional<double> LastRunSeconds;
		double BiasBarUntil = 0.0;
		bool bWasFinished = false;
	};

	/** Mise en page « lapTimer » : boîtier chrono, chiffres à sept segments italiques, segments éteints à peine visibles. */
	class FLapTimerLayout final : public FRacingDashLayout
	{
	public:
		using FRacingDashLayout::FRacingDashLayout;

	protected:
		virtual void DrawLayout(FRacingDashPainter& P) override
		{
			const double Shown = StageRunning() || StageFinished() ? Data.Stage.elapsed_seconds : 0.0;
			SegmentText(P, FormatTime(Shown), P.Width * 0.5f, P.Height * 0.07f, P.Height * 0.56f, P.Width * 0.94f);
			if (const TOptional<double> Delta = StageDelta())
				SegmentText(P, FormatSplit(*Delta), P.Width * 0.5f, P.Height * 0.71f, P.Height * 0.22f, P.Width * 0.94f);
			else if (!StageRunning())
				SegmentText(P, StageFinished() ? TEXT("FIn") : TEXT("PrEt"), P.Width * 0.5f, P.Height * 0.71f, P.Height * 0.22f, P.Width * 0.94f);
		}

	private:
		static constexpr float Slant = 0.12f;          // italique : décalage horizontal par unité de hauteur
		static constexpr float CellWidth = 0.5f;       // largeur d'une cellule, × hauteur
		static constexpr float Advance = 0.64f;        // pas des chiffres, × hauteur
		static constexpr float NarrowAdvance = 0.26f;  // pas de ':' et '.', × hauteur
		static constexpr float Thickness = 0.11f;      // épaisseur d'un segment, × hauteur
		static constexpr float GhostAlpha = 0.08f;     // segments éteints

		static bool IsNarrow(TCHAR C) { return C == TEXT(':') || C == TEXT('.'); }

		// Bits : a (haut) = 1, b = 2, c = 4, d (bas) = 8, e = 16, f = 32, g (milieu) = 64.
		static int32 Mask(TCHAR C)
		{
			switch (C)
			{
			case TEXT('0'): return 63; case TEXT('1'): return 6; case TEXT('2'): return 91; case TEXT('3'): return 79;
			case TEXT('4'): return 102; case TEXT('5'): return 109; case TEXT('6'): return 125; case TEXT('7'): return 7;
			case TEXT('8'): return 127; case TEXT('9'): return 111; case TEXT('-'): case TEXT('+'): return 64;
			case TEXT('P'): return 115; case TEXT('r'): return 80; case TEXT('E'): return 121; case TEXT('t'): return 120;
			case TEXT('F'): return 113; case TEXT('I'): return 6; case TEXT('n'): return 84;
			default: return 0;
			}
		}

		static FVector2D Sheared(float X, float Top, float Height, float LocalX, float LocalY)
		{
			return FVector2D(X + LocalX + (Height - LocalY) * Slant, Top + LocalY);
		}

		/** Segment hexagonal centré sur Axis (ligne ou colonne), de From à To en coordonnées de cellule. */
		static void SegmentBar(FRacingDashPainter& P, float X, float Top, float Height, float Axis, float From, float To, bool bVertical,
			const FLinearColor& Color)
		{
			const float H = Height * Thickness * 0.5f;
			const FVector2D Vertical[6] = { { Axis, From }, { Axis + H, From + H }, { Axis + H, To - H }, { Axis, To }, { Axis - H, To - H }, { Axis - H, From + H } };
			const FVector2D Horizontal[6] = { { From, Axis }, { From + H, Axis - H }, { To - H, Axis - H }, { To, Axis }, { To - H, Axis + H }, { From + H, Axis + H } };
			FVector2D Points[6];
			for (int32 i = 0; i < 6; ++i)
			{
				const FVector2D& Local = bVertical ? Vertical[i] : Horizontal[i];
				Points[i] = Sheared(X, Top, Height, Local.X, Local.Y);
			}
			P.Polygon(MakeArrayView(Points, 6), Color);
		}

		static void Segment(FRacingDashPainter& P, int32 Index, float X, float Top, float Height, const FLinearColor& Color)
		{
			const float W = Height * CellWidth, T = Height * Thickness, Gap = T * 0.15f, Mid = Height * 0.5f;
			switch (Index)
			{
			case 0: SegmentBar(P, X, Top, Height, T / 2, T / 2 + Gap, W - T / 2 - Gap, false, Color); break;
			case 1: SegmentBar(P, X, Top, Height, W - T / 2, T / 2 + Gap, Mid - Gap, true, Color); break;
			case 2: SegmentBar(P, X, Top, Height, W - T / 2, Mid + Gap, Height - T / 2 - Gap, true, Color); break;
			case 3: SegmentBar(P, X, Top, Height, Height - T / 2, T / 2 + Gap, W - T / 2 - Gap, false, Color); break;
			case 4: SegmentBar(P, X, Top, Height, T / 2, Mid + Gap, Height - T / 2 - Gap, true, Color); break;
			case 5: SegmentBar(P, X, Top, Height, T / 2, T / 2 + Gap, Mid - Gap, true, Color); break;
			default: SegmentBar(P, X, Top, Height, Mid, T / 2 + Gap, W - T / 2 - Gap, false, Color); break;
			}
		}

		static void Dot(FRacingDashPainter& P, float X, float Top, float Height, float CenterY, float Size)
		{
			const FVector2D Square[4] = { Sheared(X, Top, Height, 0.f, CenterY - Size / 2), Sheared(X, Top, Height, Size, CenterY - Size / 2),
				Sheared(X, Top, Height, Size, CenterY + Size / 2), Sheared(X, Top, Height, 0.f, CenterY + Size / 2) };
			P.Polygon(MakeArrayView(Square, 4), InkWhite);
		}

		/** Texte centré à sept segments, chiffres de hauteur Height, réduit pour tenir dans MaxWidth. */
		static void SegmentText(FRacingDashPainter& P, const FString& Value, float CenterX, float Top, float Height, float MaxWidth)
		{
			float Measured = 0.f;
			for (const TCHAR C : Value) Measured += IsNarrow(C) ? NarrowAdvance : Advance;
			Measured = (Measured - (Advance - CellWidth)) * Height + Height * Slant;
			if (Measured > MaxWidth)
			{
				Top += Height * (1.f - MaxWidth / Measured) / 2.f;
				Height *= MaxWidth / Measured;
				Measured = MaxWidth;
			}
			float X = CenterX - Measured / 2.f;
			const FLinearColor Ghost(InkWhite.R, InkWhite.G, InkWhite.B, GhostAlpha);
			for (const TCHAR C : Value)
			{
				if (IsNarrow(C))
				{
					const float Size = Height * Thickness, DotX = X + (Height * NarrowAdvance - Size) / 2.f - Height * 0.04f;
					if (C == TEXT(':'))
					{
						Dot(P, DotX, Top, Height, Height * 0.3f, Size);
						Dot(P, DotX, Top, Height, Height * 0.7f, Size);
					}
					else Dot(P, DotX, Top, Height, Height - Size / 2.f, Size);
					X += Height * NarrowAdvance;
					continue;
				}
				const int32 Bits = Mask(C);
				for (int32 i = 0; i < 7; ++i) Segment(P, i, X, Top, Height, (Bits & (1 << i)) != 0 ? InkWhite : Ghost);
				if (C == TEXT('+'))
					SegmentBar(P, X, Top, Height, Height * CellWidth / 2.f, Height * 0.22f, Height * 0.78f, true, InkWhite);
				X += Height * Advance;
			}
		}
	};
}

TUniquePtr<FRacingDashLayout> FRacingDashLayout::Create(const FString& Layout, const TArray<FString>& Pages, const FString& FirstPage,
	const FRacingDashLimits& Limits)
{
	if (Layout == TEXT("gt3")) return MakeUnique<FGt3Layout>(Pages, FirstPage, Limits);
	if (Layout == TEXT("lapTimer")) return MakeUnique<FLapTimerLayout>(Pages, FirstPage, Limits);
	return nullptr;
}
