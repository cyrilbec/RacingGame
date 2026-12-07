#pragma once

#include "Commandlets/Commandlet.h"
#include "RgBuildNiagaraCommandlet.generated.h"

/** Construit les ressources Niagara du jeu par l'API C++ de NiagaraEditor : UnrealEditor-Cmd -run=RgBuildNiagara. */
UCLASS()
class URgBuildNiagaraCommandlet : public UCommandlet
{
	GENERATED_BODY()

public:
	URgBuildNiagaraCommandlet();
	virtual int32 Main(const FString& Params) override;

	/** Alimentation par lot (tableaux utilisateur + compte) : 0 si les nombres de particules vivantes attendus sont observés. */
	static int32 Feed(const FString& Full);

private:
	int32 Verify(const FString& Full);
};
