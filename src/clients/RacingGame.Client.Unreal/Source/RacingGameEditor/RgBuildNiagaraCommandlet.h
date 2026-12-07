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

	/** Construit /Game/Generated/Niagara/NS_RgParticles : un émetteur E_<Kind> par genre de pneu (RgNiagaraParticles.cpp). */
	static int32 BuildParticles();
	/** Recharge NS_RgParticles (autre processus) et vérifie les émetteurs et paramètres utilisateur du contrat. */
	static int32 VerifyParticles();

private:
	int32 Verify(const FString& Full);
};
