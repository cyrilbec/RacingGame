#pragma once

// Garde-fou G6 (plan 78) : inclus en premier par chaque .cpp du module (tools/unreal/check-boundary.ps1).
// C4061 et C4062 (énumérateur non traité dans un switch) sont des erreurs de compilation.
#if defined(_MSC_VER)
// En-têtes du moteur dont les switch sans default sont compilés ici, avant le pragma : leurs gardes d'inclusion les
// figent hors de la portée de l'erreur (inclus tels quels par des .cpp du module ; le moteur ne change pas).
#include "CoreMinimal.h"
#include "DynamicResolutionState.h"
#include "Engine/TextureRenderTarget2D.h"
#include "ShaderCompiler.h"
#pragma warning(error: 4061 4062)
#endif
