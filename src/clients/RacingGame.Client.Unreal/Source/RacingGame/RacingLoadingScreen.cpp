#include "RacingGameStrict.h"
#include "RacingLoadingScreen.h"
#include "Engine/Engine.h"
#include "Engine/GameViewportClient.h"
#include "Styling/CoreStyle.h"
#include "Widgets/Layout/SBorder.h"
#include "Widgets/Layout/SBox.h"
#include "Widgets/Notifications/SProgressBar.h"
#include "Widgets/SBoxPanel.h"
#include "Widgets/Text/STextBlock.h"

void FRacingLoadingScreen::Show()
{
	if (Widget.IsValid() || !GEngine || !GEngine->GameViewport) return;
	const TSharedRef<FState> Shared = State;
	Widget = SNew(SBorder)
		.BorderImage(FCoreStyle::Get().GetBrush("WhiteBrush"))
		.BorderBackgroundColor(FLinearColor::FromSRGBColor(FColor(13, 13, 15)))
		.HAlign(HAlign_Center)
		.VAlign(VAlign_Center)
		[
			SNew(SVerticalBox)
			+ SVerticalBox::Slot().AutoHeight().HAlign(HAlign_Center).Padding(0.f, 0.f, 0.f, 12.f)
			[
				SNew(STextBlock)
				.Font(FCoreStyle::GetDefaultFontStyle("Regular", 18))
				.ColorAndOpacity(FLinearColor::White)
				.Text_Lambda([Shared]() { return FText::FromString(Shared->Label); })
			]
			+ SVerticalBox::Slot().AutoHeight()
			[
				SNew(SBox).WidthOverride(600.f).HeightOverride(28.f)
				[
					SNew(SProgressBar).Percent_Lambda([Shared]() { return TOptional<float>(Shared->Fraction); })
				]
			]
		];
	// Au-dessus du HUD et de tout autre widget.
	GEngine->GameViewport->AddViewportWidgetContent(Widget.ToSharedRef(), 1000);
}

void FRacingLoadingScreen::Close()
{
	if (Widget.IsValid() && GEngine && GEngine->GameViewport) GEngine->GameViewport->RemoveViewportWidgetContent(Widget.ToSharedRef());
	Widget.Reset();
}
