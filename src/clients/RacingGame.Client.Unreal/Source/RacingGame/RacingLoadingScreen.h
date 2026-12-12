#pragma once

#include "CoreMinimal.h"

class SWidget;

/**
 * Écran de chargement (comme LoadingScreen.cs, Godot) : libellé de l'étape et barre de progression par-dessus le jeu.
 * La barre ne recule jamais. Un changement de carte retire les widgets : la dernière image reste à l'écran pendant qu'il bloque.
 */
class FRacingLoadingScreen
{
public:
	FRacingLoadingScreen() = default;
	~FRacingLoadingScreen() { Close(); }
	FRacingLoadingScreen(const FRacingLoadingScreen&) = delete;
	FRacingLoadingScreen& operator=(const FRacingLoadingScreen&) = delete;

	/** Sans effet hors fenêtre de jeu. */
	void Show();
	void SetLabel(const FString& InLabel) { State->Label = InLabel; }
	/** Fraction de 0 à 1. */
	void Advance(float Fraction) { State->Fraction = FMath::Max(State->Fraction, FMath::Clamp(Fraction, 0.f, 1.f)); }
	void Close();

private:
	/** Partagé avec les attributs du widget, qui peut survivre à cet objet le temps d'une image. */
	struct FState
	{
		FString Label;
		float Fraction = 0.f;
	};

	TSharedRef<FState> State = MakeShared<FState>();
	TSharedPtr<SWidget> Widget;
};
