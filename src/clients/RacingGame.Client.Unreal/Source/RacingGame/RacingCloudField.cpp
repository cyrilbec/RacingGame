#include "RacingGameStrict.h"
#include "RacingCloudField.h"
#include "Engine/Texture2D.h"
#include "Algo/Sort.h"

namespace
{
	// Gradient pseudo-aleatoire d'un noeud du reseau (graine, octave, coordonnees ramenees a la periode).
	FORCEINLINE FVector2f Gradient(int32 X, int32 Y, int32 Octave)
	{
		uint32 H = (uint32)X * 0x8da6b343u ^ (uint32)Y * 0xd8163841u ^ (uint32)(Octave + 1) * 0xcb1ab31fu ^ (uint32)FRacingCloudField::Seed * 0x9e3779b9u;
		H ^= H >> 15; H *= 0x2c1b3c6du; H ^= H >> 12; H *= 0x297a2d39u; H ^= H >> 15;
		const float A = (H & 0xffffu) * (2.f * PI / 65536.f);
		return FVector2f(FMath::Cos(A), FMath::Sin(A));
	}

	FORCEINLINE float Fade(float T) { return T * T * T * (T * (T * 6.f - 15.f) + 10.f); }

	// Perlin 2D periodique : Period noeuds sur la largeur de la texture.
	float Perlin(float X, float Y, int32 Period, int32 Octave)
	{
		const int32 X0 = FMath::FloorToInt(X), Y0 = FMath::FloorToInt(Y);
		const float Fx = X - X0, Fy = Y - Y0;
		float V[4];
		for (int32 I = 0; I < 4; ++I)
		{
			const int32 Dx = I & 1, Dy = I >> 1;
			const FVector2f G = Gradient((X0 + Dx) % Period, (Y0 + Dy) % Period, Octave);
			V[I] = G.X * (Fx - Dx) + G.Y * (Fy - Dy);
		}
		const float U = Fade(Fx), W = Fade(Fy);
		return FMath::Lerp(FMath::Lerp(V[0], V[1], U), FMath::Lerp(V[2], V[3], U), W);
	}
}

void FRacingCloudField::Generate(TArray<uint8>& Out)
{
	const int32 N = Size * Size;
	// Reseau de base : 8 noeuds sur la texture (frequence 1/128, voisine de 1/130 pour rester periodique), doublee a chaque octave.
	TArray<float> Value;
	Value.SetNumUninitialized(N);
	for (int32 Y = 0; Y < Size; ++Y)
	{
		for (int32 X = 0; X < Size; ++X)
		{
			float Sum = 0.f, Amp = 1.f;
			int32 Period = 8;
			for (int32 O = 0; O < 5; ++O)
			{
				Sum += Amp * Perlin((float)X * Period / Size, (float)Y * Period / Size, Period, O);
				Amp *= 0.5f;
				Period *= 2;
			}
			Value[Y * Size + X] = Sum;
		}
	}
	// Egalisation exacte par rang : la part de pixels au-dessus de 1 - c vaut c.
	TArray<int32> Order;
	Order.SetNumUninitialized(N);
	for (int32 I = 0; I < N; ++I) Order[I] = I;
	Algo::Sort(Order, [&Value](int32 A, int32 B) { return Value[A] < Value[B] || (Value[A] == Value[B] && A < B); });
	Out.SetNumUninitialized(N);
	for (int32 Rank = 0; Rank < N; ++Rank)
	{
		Out[Order[Rank]] = (uint8)FMath::Clamp(FMath::RoundToInt(255.f * (Rank + 0.5f) / N), 0, 255);
	}
}

UTexture2D* FRacingCloudField::CreateTexture()
{
	TArray<uint8> Pixels;
	Generate(Pixels);
	UTexture2D* Texture = UTexture2D::CreateTransient(Size, Size, PF_G8);
	if (!Texture) return nullptr;
	Texture->SRGB = false;
	Texture->AddressX = TA_Wrap;
	Texture->AddressY = TA_Wrap;
	Texture->Filter = TF_Bilinear;
	Texture->NeverStream = true;
	Texture->MipGenSettings = TMGS_NoMipmaps;
	FTexture2DMipMap& Mip = Texture->GetPlatformData()->Mips[0];
	void* Data = Mip.BulkData.Lock(LOCK_READ_WRITE);
	FMemory::Memcpy(Data, Pixels.GetData(), Pixels.Num());
	Mip.BulkData.Unlock();
	Texture->UpdateResource();
	return Texture;
}
