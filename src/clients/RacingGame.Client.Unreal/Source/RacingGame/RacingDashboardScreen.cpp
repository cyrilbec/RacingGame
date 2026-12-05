#include "RacingDashboardScreen.h"
#include "CanvasItem.h"
#include "Engine/Canvas.h"
#include "Engine/Font.h"
#include "Fonts/FontMeasure.h"
#include "Framework/Application/SlateApplication.h"
#include "Rendering/SlateRenderer.h"
#include "RenderUtils.h"

namespace
{
	/** Police du moteur (Roboto) à la taille demandée en pixels (Slate compte en points à 96 ppp). */
	FSlateFontInfo DashFont(float Size)
	{
		static TWeakObjectPtr<UFont> Roboto;
		if (!Roboto.IsValid()) Roboto = LoadObject<UFont>(nullptr, TEXT("/Engine/EngineFonts/Roboto.Roboto"));
		return FSlateFontInfo(Roboto.Get(), Size * 0.75f, FName(TEXT("Regular")));
	}

	struct FTextBox
	{
		float Width = 0.f;
		float Ascent = 0.f;
		float LineHeight = 0.f;
	};

	FTextBox Measure(const FString& Value, const FSlateFontInfo& Font)
	{
		FTextBox Box;
		if (!FSlateApplication::IsInitialized()) return Box;
		const TSharedRef<FSlateFontMeasure> Service = FSlateApplication::Get().GetRenderer()->GetFontMeasureService();
		Box.Width = static_cast<float>(Service->Measure(Value, Font).X);
		Box.LineHeight = Service->GetMaxCharacterHeight(Font);
		Box.Ascent = Box.LineHeight + Service->GetBaseline(Font);   // GetBaseline : jambage, négatif
		return Box;
	}

	/** Damier de diagnostic. */
	class FCheckerLayout final : public FRacingDashLayout
	{
	public:
		FCheckerLayout() : FRacingDashLayout({ TEXT("damier") }, FString(), FRacingDashLimits()) {}

	protected:
		virtual void DrawLayout(FRacingDashPainter& P) override
		{
			const float W = P.Width / 8.f, H = P.Height / 8.f;
			const float Size = FMath::Min(H * 0.9f, W * 0.55f);
			for (int32 Row = 0; Row < 8; ++Row)
				for (int32 Column = 0; Column < 8; ++Column)
				{
					const int32 Number = Row * 8 + Column;
					const bool bLight = ((Row + Column) & 1) == 0;
					FLinearColor Fill = bLight ? FLinearColor(0.85f, 0.85f, 0.85f) : FLinearColor(0.08f, 0.08f, 0.08f);
					if (Number == 0) Fill = FLinearColor(0.9f, 0.05f, 0.05f);
					if (Number == 7) Fill = FLinearColor(0.05f, 0.75f, 0.1f);
					if (Number == 56) Fill = FLinearColor(0.1f, 0.25f, 0.95f);
					P.Rect(Column * W, Row * H, W, H, Fill);
					P.Text(FString::FromInt(Number), (Column + 0.5f) * W, Row * H + H * 0.5f + Size * 0.36f, Size,
						bLight && Number != 0 && Number != 56 ? FLinearColor::Black : FLinearColor::White, FRacingDashPainter::EAlign::Center);
				}
		}
	};
}

void FRacingDashPainter::Rect(float X, float Y, float W, float H, const FLinearColor& Color)
{
	if (W <= 0.f || H <= 0.f) return;
	FCanvasTileItem Item(FVector2D(X, Y), FVector2D(W, H), Color);
	Item.BlendMode = SE_BLEND_Translucent;
	Canvas.DrawItem(Item);
}

void FRacingDashPainter::Outline(float X, float Y, float W, float H, const FLinearColor& Color, float Thickness)
{
	const float Half = Thickness * 0.5f;
	Rect(X - Half, Y - Half, W + Thickness, Thickness, Color);
	Rect(X - Half, Y + H - Half, W + Thickness, Thickness, Color);
	Rect(X - Half, Y + Half, Thickness, H - Thickness, Color);
	Rect(X + W - Half, Y + Half, Thickness, H - Thickness, Color);
}

void FRacingDashPainter::Polygon(TArrayView<const FVector2D> Points, const FLinearColor& Color)
{
	for (int32 i = 2; i < Points.Num(); ++i)
	{
		FCanvasTriangleItem Item(Points[0], Points[i - 1], Points[i], GWhiteTexture);
		Item.SetColor(Color);
		Item.BlendMode = SE_BLEND_Translucent;
		Canvas.DrawItem(Item);
	}
}

void FRacingDashPainter::Text(const FString& Value, float X, float Baseline, float Size, const FLinearColor& Color, EAlign Align)
{
	if (Value.IsEmpty()) return;
	const FSlateFontInfo Font = DashFont(Size);
	const FTextBox Box = Measure(Value, Font);
	const float Left = Align == EAlign::Center ? X - Box.Width * 0.5f : Align == EAlign::Right ? X - Box.Width : X;
	// Mélange par défaut de l'élément (alpha des glyphes) : ne pas le remplacer.
	FCanvasTextItem Item(FVector2D(FMath::RoundToFloat(Left), FMath::RoundToFloat(Baseline - Box.Ascent)), FText::FromString(Value), Font, Color);
	Canvas.DrawItem(Item);
}

void FRacingDashPainter::MultilineCentered(const FString& Value, float CenterX, float FirstBaseline, float MaxWidth, float Size,
	int32 MaxLines, const FLinearColor& Color)
{
	const FSlateFontInfo Font = DashFont(Size);
	TArray<FString> Paragraphs, Lines;
	Value.ParseIntoArray(Paragraphs, TEXT("\n"), false);
	for (const FString& Paragraph : Paragraphs)
	{
		TArray<FString> Words;
		Paragraph.ParseIntoArrayWS(Words);
		FString Line;
		for (const FString& Word : Words)
		{
			const FString Candidate = Line.IsEmpty() ? Word : Line + TEXT(" ") + Word;
			if (!Line.IsEmpty() && Measure(Candidate, Font).Width > MaxWidth)
			{
				Lines.Add(Line);
				Line = Word;
			}
			else Line = Candidate;
		}
		Lines.Add(Line);
	}
	const float LineHeight = Measure(Value, Font).LineHeight;
	for (int32 i = 0; i < FMath::Min(Lines.Num(), MaxLines); ++i)
		Text(Lines[i], CenterX, FirstBaseline + i * LineHeight, Size, Color, EAlign::Center);
}

FRacingDashLayout::FRacingDashLayout(const TArray<FString>& InPages, const FString& FirstPage, const FRacingDashLimits& InLimits)
	: Limits(InLimits), Pages(InPages)
{
	Page = FMath::Max(0, Pages.IndexOfByKey(FirstPage));
}

TUniquePtr<FRacingDashLayout> FRacingDashLayout::CreateChecker() { return MakeUnique<FCheckerLayout>(); }

void FRacingDashLayout::Present(const FRacingDashData& InData, double InClock)
{
	Data = InData;
	Clock = InClock;
	OnPresented();
}

void FRacingDashLayout::StepPage(int32 Delta)
{
	if (Pages.Num() > 0) Page = ((Page + Delta) % Pages.Num() + Pages.Num()) % Pages.Num();
}

void FRacingDashLayout::Notify(const FString& Text, double InClock)
{
	constexpr double NoticeSeconds = 1.6;
	Notice = Text;
	NoticeUntil = InClock + NoticeSeconds;
}

void FRacingDashLayout::Draw(FRacingDashPainter& Painter)
{
	Painter.Rect(0.f, 0.f, Painter.Width, Painter.Height, FLinearColor(0.015f, 0.02f, 0.03f));
	DrawLayout(Painter);
	if (Clock < NoticeUntil) DrawNotice(Painter);
}

TOptional<float> FRacingDashLayout::Signal(ERacingSignal Id) const
{
	return Available(Id) ? TOptional<float>(Data.Signals.values.items[static_cast<int32>(Id)]) : TOptional<float>();
}

FString FRacingDashLayout::FormatTime(double Seconds)
{
	const int32 Minutes = static_cast<int32>(Seconds / 60.0);
	return FString::Printf(TEXT("%d:%06.3f"), Minutes, Seconds - Minutes * 60.0);
}

FString FRacingDashLayout::FormatSplit(double Seconds)
{
	if (FMath::Abs(Seconds) < 0.005) return TEXT("0.00");
	return FString::Printf(TEXT("%s%.2f"), Seconds > 0.0 ? TEXT("+") : TEXT("-"), FMath::Abs(Seconds));
}
