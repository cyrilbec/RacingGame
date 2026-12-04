# Contrat — réglages du projet et état du rendu

Lu par les prompts 03 et 13. `P` = `src/clients/RacingGame.Client.Unreal`.

## `P/Config/DefaultEngine.ini` (sections à ajouter)

```ini
[/Script/Engine.RendererSettings]
r.DynamicGlobalIlluminationMethod=1
r.ReflectionMethod=1
r.Shadow.Virtual.Enable=1
r.GenerateMeshDistanceFields=True
r.RayTracing=True
r.Lumen.HardwareRayTracing=True
r.Nanite.ProjectEnabled=True
r.AllowStaticLighting=False
r.AntiAliasingMethod=4
r.DefaultFeature.AutoExposure=True
r.DefaultFeature.AutoExposure.Method=0
r.DefaultFeature.AutoExposure.ExtendDefaultLuminanceRange=True
r.DefaultFeature.MotionBlur=True
r.SkinCache.CompileShaders=True

[/Script/WindowsTargetPlatform.WindowsTargetSettings]
DefaultGraphicsRHI=DefaultGraphicsRHI_DX12
+D3D12TargetedShaderFormats=PCD3D_SM6

[/Script/Engine.Engine]
bSmoothFrameRate=False
```

Prompt 13 seulement : `r.Substrate=True` dans `[/Script/Engine.RendererSettings]`.

## `RacingRender` (`P/Source/RacingGame/RacingRender.h` et `.cpp`)

```cpp
DECLARE_LOG_CATEGORY_EXTERN(LogRacingRender, Log, All);
namespace RacingRender
{
	bool SetCVar(const TCHAR* Name, float Value);          // ECVF_SetByCode ; absente : Error « RG_RENDER cvar absente : <nom> », rend false
	bool SetCVarOptional(const TCHAR* Name, float Value);  // absente : Log « RG_RENDER cvar facultative absente : <nom> », rend false
	float GetCVar(const TCHAR* Name, float Fallback);      // absente : Fallback, sans journal
	void LogState();                                       // une ligne « RG_RENDER etat ... »
}
```

Ligne d'état, dans cet ordre, valeurs lues par `GetCVar(…, -1)` :

`RG_RENDER etat rhi=<GDynamicRHI->GetName()> gi=<r.DynamicGlobalIlluminationMethod> reflets=<r.ReflectionMethod> vsm=<r.Shadow.Virtual.Enable> rt=<IsRayTracingEnabled() ? 1 : 0> lumen_hwrt=<r.Lumen.HardwareRayTracing> nanite=<r.Nanite.ProjectEnabled> aa=<r.AntiAliasingMethod> ecran=<r.ScreenPercentage> substrate=<r.Substrate> dlss=<r.NGX.DLSS.Enable>`

`LogState` est appelé par `ARacingGameMode::StartPlay`, avec ou sans hôte, seulement si `FApp::CanEverRender()`.

Attendu après le prompt 03 : `rhi=D3D12 gi=1 reflets=1 vsm=1 rt=1 lumen_hwrt=1 nanite=1 aa=4`.
