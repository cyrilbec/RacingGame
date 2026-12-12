#include "RacingGameStrict.h"
#include "RacingPerfOverlay.h"
#include "Engine/Canvas.h"
#include "Engine/Engine.h"
#include "Engine/Font.h"
#include "Engine/Texture.h"
#include "CanvasItem.h"
#include "RenderingThread.h"
#include "RHI.h"
#include "HAL/PlatformTime.h"

// Portage de l'overlay Godot (PerfOverlay) : mêmes lignes, mêmes formats, mêmes calculs (contrat-overlay.md).
// Les valeurs « dernière image » sont lues à l'échéance de la fenêtre ; une mesure absente s'affiche « n/d ».

namespace
{
	constexpr float WindowSeconds = 0.5f;
	constexpr float MarginRef = 12.f;   // marge et remplissage en pixels d'un écran 1 080 p
	constexpr float PadRef = 6.f;
	constexpr float LabelColumn = 11.f; // largeur des libellés, en caractères

	struct FPerfState
	{
		float Elapsed = 0.f;          // durée écoulée dans la fenêtre (s)
		int32 Frames = 0;             // images de la fenêtre
		float Worst = 0.f;            // plus long temps entre images de la fenêtre (s)

		TArray<FString> Lines;        // texte reconstruit à l'échéance
		TArray<FText> Texts;         // même texte, pour le dessin sans allocation

		bool bMeasured = false;       // largeur et hauteur mesurées sur la police du canevas
		float Width = 0.f;            // largeur maximale d'une ligne (px à l'échelle 1)
		float LineHeight = 0.f;       // hauteur d'une ligne (px à l'échelle 1)
	};

	FPerfState State;

	FString Row(const TCHAR* Label, const FString& Value)
	{
		FString Padded(Label);
		while (Padded.Len() < LabelColumn) Padded.AppendChar(TEXT(' '));
		return Padded + Value;
	}

	FString Ms(double Milliseconds)
	{
		return FString::Printf(TEXT("%.1f ms"), Milliseconds);
	}

	/** Reconstruit les lignes à partir de la fenêtre écoulée et des compteurs de la dernière image. */
	void Rebuild()
	{
		const int32 N = State.Frames;
		const double Seconds = State.Elapsed;
		const double Average = N > 0 ? Seconds * 1000.0 / N : 0.0;
		const double Fps = Seconds > 0.0 ? N / Seconds : 0.0;

		const double CpuRender = FPlatformTime::ToMilliseconds(GRenderThreadTime);
		const double Gpu = FPlatformTime::ToMilliseconds(RHIGetGPUFrameCycles(0));
		const uint32 DrawCalls = GNumDrawCallsRHI[0];
		const double PrimitivesMillions = GNumPrimitivesDrawnRHI[0] / 1000000.0;

		State.Lines.Reset();
		State.Lines.Add(Row(TEXT("Image"), Ms(Average)));
		State.Lines.Add(Row(TEXT("FPS"), FString::Printf(TEXT("%d"), static_cast<int32>(FMath::RoundToInt(Fps)))));
		State.Lines.Add(Row(TEXT("Pire"), Ms(State.Worst * 1000.0)));
		State.Lines.Add(Row(TEXT("CPU rendu"), Ms(CpuRender)));
		State.Lines.Add(Row(TEXT("GPU"), Ms(Gpu)));
		State.Lines.Add(Row(TEXT("Dessins"), FString::Printf(TEXT("%u"), DrawCalls)));
		State.Lines.Add(Row(TEXT("Primitives"), FString::Printf(TEXT("%.2f M"), PrimitivesMillions)));
		State.Lines.Add(Row(TEXT("VRAM"), TEXT("n/d")));   // Unreal n'expose pas la mémoire vidéo utilisée
		State.Lines.Add(FString::Printf(TEXT("Unreal %d.%d"), ENGINE_MAJOR_VERSION, ENGINE_MINOR_VERSION));

		State.Texts.Reset();
		for (const FString& Line : State.Lines) State.Texts.Add(FText::FromString(Line));
		State.bMeasured = false;
	}
}

namespace RacingPerfOverlay
{
	void Tick(float DeltaSeconds)
	{
		State.Elapsed += DeltaSeconds;
		++State.Frames;
		State.Worst = FMath::Max(State.Worst, DeltaSeconds);
		if (State.Elapsed < WindowSeconds) return;

		Rebuild();
		State.Elapsed = 0.f;
		State.Frames = 0;
		State.Worst = 0.f;
	}

	void Draw(UCanvas* Canvas, float Scale)
	{
		if (!Canvas || !GEngine || State.Texts.Num() == 0) return;
		UFont* Font = GEngine->GetSmallFont();
		if (!Font) return;

		if (!State.bMeasured)
		{
			State.Width = 0.f;
			State.LineHeight = 0.f;
			for (const FString& Line : State.Lines)
			{
				float XL = 0.f, YL = 0.f;
				Canvas->StrLen(Font, Line, XL, YL);
				State.Width = FMath::Max(State.Width, XL);
				State.LineHeight = FMath::Max(State.LineHeight, YL);
			}
			State.bMeasured = true;
		}

		const float Margin = MarginRef * Scale;
		const float Pad = PadRef * Scale;
		const float LineStep = State.LineHeight * Scale;
		const float BoxWidth = State.Width * Scale + 2.f * Pad;
		const float BoxHeight = LineStep * State.Texts.Num() + 2.f * Pad;
		const float X = Canvas->SizeX - Margin - BoxWidth;
		const float Y = Margin;

		// Fond noir à 60 % d'opacité.
		FCanvasTileItem Background(FVector2D(X, Y), GWhiteTexture, FVector2D(BoxWidth, BoxHeight), FLinearColor(0.f, 0.f, 0.f, 0.6f));
		Background.BlendMode = SE_BLEND_Translucent;
		Canvas->DrawItem(Background);

		for (int32 Index = 0; Index < State.Texts.Num(); ++Index)
		{
			FCanvasTextItem Item(FVector2D(X + Pad, Y + Pad + LineStep * Index), State.Texts[Index], Font, FLinearColor::White);
			Item.Scale = FVector2D(Scale, Scale);
			Canvas->DrawItem(Item);
		}
	}
}
