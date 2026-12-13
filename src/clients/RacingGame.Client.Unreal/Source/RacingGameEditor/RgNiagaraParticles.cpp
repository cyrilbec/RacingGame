// Plan 81, prompt 06 : construction de NS_RgParticles (un émetteur E_<Kind> par genre de pneu) par l'API externe de NiagaraEditor.
// Contrat : docs/plans/81-particules-natives/contrat-niagara.md et contrat-apparences.md. Les valeurs de la table ne sont que les
// défauts des paramètres utilisateur : le C++ du jeu les repose depuis rg_host_particle_looks.
#include "RgBuildNiagaraCommandlet.h"

#include "JsonObjectConverter.h"
#include "Misc/FileHelper.h"
#include "Misc/PackageName.h"
#include "NiagaraDataInterfaceArrayFloat.h"
#include "NiagaraEmitter.h"
#include "NiagaraEmitterHandle.h"
#include "NiagaraVolumeRendererProperties.h"
#include "NiagaraExternalSystemEditorUtilities.h"
#include "NiagaraScript.h"
#include "NiagaraSystem.h"
#include "NiagaraTypes.h"
#include "UObject/Package.h"
#include "UObject/SavePackage.h"

DEFINE_LOG_CATEGORY_STATIC(LogRgParticles, Log, All);

namespace
{
	const TCHAR* SystemPath = TEXT("/Game/Generated/Niagara");
	const TCHAR* SystemName = TEXT("NS_RgParticles");
	const TCHAR* MaterialFolder = TEXT("/Game/Generated/Materials/");

	// Valeurs de contrat-apparences.md (unités SI converties en cm).
	struct FKindRow
	{
		const TCHAR* Name; int32 Shape; int32 Collides; int32 Lit; int32 Fade;
		float Life, LifeRandom, Gravity, DampMin, DampMax, BaseM, ScaleMin, ScaleMax;
		float SizeStart, SizeMidT, SizeMid, SizeEnd, Opacity, ShadeMin, ShadeMax, Restitution, Friction;
		float R, G, B;
	};
	const FKindRow Kinds[] = {
		{TEXT("Smoke"), 0, 0, 0, 0, 1.8f, 0.3f, 0.7f, 0.8f, 1.6f, 1.f, 0.5f, 0.9f, 0.4f, 0.35f, 1.6f, 3.2f, 0.8f, 1.f, 1.f, 0.f, 0.f, 1.f, 1.f, 1.f},
		{TEXT("Steam"), 0, 0, 0, 0, 1.0f, 0.3f, 1.2f, 1.2f, 2.f, 1.f, 0.4f, 0.7f, 0.4f, 0.35f, 1.3f, 2.2f, 0.3f, 1.f, 1.f, 0.f, 0.f, 0.95f, 0.97f, 1.f},
		{TEXT("Dust"), 0, 0, 1, 0, 4.0f, 0.3f, 0.15f, 1.2f, 2.4f, 1.f, 0.35f, 0.8f, 0.25f, 0.35f, 1.5f, 3.6f, 0.28f, 1.f, 1.f, 0.f, 0.f, 1.f, 1.f, 1.f},
		{TEXT("Grain"), 1, 1, 1, 2, 1.8f, 0.3f, -9.81f, 0.5f, 4.f, 1.f, 0.5f, 1.8f, 1.f, 0.35f, 1.f, 1.f, 1.f, 0.7f, 1.2f, 0.f, 0.f, 1.f, 1.f, 1.f},
		{TEXT("Sheet"), 1, 1, 1, 0, 0.8f, 0.3f, -9.81f, 1.f, 3.f, 1.f, 0.6f, 1.5f, 0.5f, 0.35f, 1.f, 1.5f, 0.85f, 0.8f, 1.1f, 0.f, 0.f, 1.f, 1.f, 1.f},
		{TEXT("Clod"), 2, 2, 1, 2, 3.0f, 0.f, -9.81f, 0.f, 0.f, 0.007f, 1.f, 1.f, 1.f, 0.85f, 1.f, 0.f, 1.f, 0.75f, 1.15f, 0.12f, 0.9f, 1.f, 1.f, 1.f},
		{TEXT("Turf"), 2, 2, 1, 2, 3.0f, 0.2f, -9.81f, 0.1f, 0.8f, 0.022f, 1.f, 1.f, 1.f, 0.85f, 1.f, 0.f, 1.f, 0.7f, 1.15f, 0.42f, 0.6f, 1.f, 1.f, 1.f},
		{TEXT("Shred"), 1, 1, 1, 2, 2.4f, 0.3f, -9.81f, 7.2f, 9.f, 0.07f, 0.6f, 1.5f, 1.f, 0.85f, 1.f, 0.f, 1.f, 0.75f, 1.25f, 0.f, 0.f, 1.f, 1.f, 1.f},
		{TEXT("SprayBow"), 0, 0, 0, 1, 0.6f, 0.3f, -9.8f, 0.f, 0.f, 1.f, 0.35f, 0.7f, 0.6f, 0.4f, 1.3f, 1.9f, 0.45f, 1.f, 1.f, 0.f, 0.f, 0.92f, 0.96f, 1.f},
		{TEXT("SprayJet"), 0, 0, 0, 1, 0.5f, 0.3f, -9.8f, 0.f, 0.f, 1.f, 0.2f, 0.45f, 0.6f, 0.4f, 1.3f, 1.9f, 0.35f, 1.f, 1.f, 0.f, 0.f, 0.92f, 0.96f, 1.f},
		// Debris : copie de Clod (contrat-particules.md) ; vie 2,5 s, dispersion 0,3, rebond (Collision = 2), éclairé.
		{TEXT("Debris"), 2, 2, 1, 2, 2.5f, 0.3f, -9.81f, 0.f, 0.f, 0.007f, 1.f, 1.f, 1.f, 0.85f, 1.f, 0.f, 1.f, 0.75f, 1.15f, 0.12f, 0.9f, 1.f, 1.f, 1.f},
	};

	// Paramètres utilisateur par émetteur (suffixes) ; vérifiés au rechargement.
	const TCHAR* ParamSuffixes[] = { TEXT("Life"), TEXT("LifeRandom"), TEXT("Gravity"), TEXT("Damping"), TEXT("Size"), TEXT("Scale"), TEXT("SizeCurve"),
		TEXT("Fade"), TEXT("Shade"), TEXT("Collision"), TEXT("Color"), TEXT("Count"), TEXT("Positions"), TEXT("Velocities"), TEXT("Extra") };

	// Mouvement de la fumée des pneus (réglage UnrealSmokeMotion), posé à chaque image par le client ; tout à zéro : mouvement simple.
	const TCHAR* SmokeAir = TEXT("User.SmokeAirVelocity");          // vent, cm/s
	const TCHAR* SmokeTurbulence = TEXT("User.SmokeTurbulence");    // accélération des tourbillons, cm/s²
	const TCHAR* SmokeCarPosition = TEXT("User.SmokeCarPosition");  // centre de la voiture, cm
	const TCHAR* SmokeCarVelocity = TEXT("User.SmokeCarVelocity");  // cm/s
	const TCHAR* SmokeWake = TEXT("User.SmokeWake");                // entraînement par le sillage, 1/s
	const TCHAR* SmokeParams[] = { SmokeAir, SmokeTurbulence, SmokeCarPosition, SmokeCarVelocity, SmokeWake };

	// Fumée : amortissement vers l'air (vent), tourbillons à composantes croisées (sans divergence), puis entraînement vers la
	// vitesse de la voiture près d'elle (2,5 m).
	FString SmokeVelocityExpression()
	{
		const FString Air = TEXT("(User.SmokeAirVelocity + (Particles.Velocity + float3(0.0, 0.0, User.Smoke_Gravity * Engine.DeltaTime) - User.SmokeAirVelocity) * exp(-Particles.RgDamp * Engine.DeltaTime)");
		const FString Swirl = TEXT(" + User.SmokeTurbulence * Engine.DeltaTime * float3("
			"sin(Particles.Position.y * 0.021 + Engine.Time * 1.3 + Particles.RgSeed * 6.28) + sin(Particles.Position.z * 0.033 - Engine.Time * 0.7), "
			"sin(Particles.Position.z * 0.025 + Engine.Time * 1.1 + Particles.RgSeed * 4.1) + sin(Particles.Position.x * 0.029 + Engine.Time * 0.9), "
			"0.4 * (sin(Particles.Position.x * 0.017 - Engine.Time * 1.2 + Particles.RgSeed * 5.3) + sin(Particles.Position.y * 0.037 + Engine.Time * 0.8))))");
		const FString Pull = TEXT("saturate(User.SmokeWake * Engine.DeltaTime * exp(-dot(float3(Particles.Position) - float3(User.SmokeCarPosition), float3(Particles.Position) - float3(User.SmokeCarPosition)) / 62500.0))");
		return TEXT("lerp(") + Air + Swirl + TEXT(", User.SmokeCarVelocity * 0.45, ") + Pull + TEXT(")");
	}

	int32 GErrors = 0;

	void Report(const FNiagaraExternalEditContext& Context, const FString& Step)
	{
		if (Context.Errors.Num() == 0) return;
		GErrors += Context.Errors.Num();
		UE_LOG(LogRgParticles, Display, TEXT("RG_NIAGARA %s : %d erreur(s)"), *Step, Context.Errors.Num());
		for (const FText& Error : Context.Errors) UE_LOG(LogRgParticles, Display, TEXT("RG_NIAGARA   %s : %s"), *Step, *Error.ToString());
	}

	FString UserName(const FKindRow& Row, const TCHAR* Suffix) { return FString::Printf(TEXT("User.%s_%s"), Row.Name, Suffix); }

	void AddUser(UNiagaraSystem* System, const FString& Name, const FNiagaraTypeDefinition& Type, FNiagaraExt_VariableValue Value, FNiagaraExternalEditContext& Edit)
	{
		FNiagaraExt_UserVariable Var;
		Var.Name = *Name;
		Var.Type = Type;
		Var.DefaultValue = Value;
		UNiagaraExternalEditUtilities::AddUserVariable(System, Var, Edit);
		Report(Edit, TEXT("AddUserVariable ") + Name);
	}

	template <typename T>
	FNiagaraExt_VariableValue Val(const T& Value)
	{
		FNiagaraExt_VariableValue Out;
		Out.InitializeAs<T>(Value);
		return Out;
	}

	void AddArray(UNiagaraSystem* System, const FString& Name, UClass* Class, FNiagaraExternalEditContext& Edit)
	{
		// Un tableau est un Data Interface : l'API externe le refuse (contrat-niagara.md, écarts) ; ajout direct aux paramètres exposés.
		const FNiagaraVariable Var(FNiagaraTypeDefinition(Class), *Name);
		FNiagaraVariable Direct = Var;
		System->GetExposedParameters().AddParameter(Direct, true);
	}

	UNiagaraScript* Script(const TCHAR* Path) { return LoadObject<UNiagaraScript>(nullptr, Path); }

	FNiagaraExt_StackItemReference Input(UNiagaraSystem* System, const FName Emitter, const TCHAR* ScriptName, const FName Module, const FName InputName)
	{
		FNiagaraExt_StackItemReference Ref(System, Emitter, ScriptName, Module);
		Ref.InputNameStack.Add(InputName);
		return Ref;
	}

	void SetHlsl(const FNiagaraExt_StackItemReference& Ref, const FString& Expression, FNiagaraExternalEditContext& Edit, const FString& Label)
	{
		FNiagaraExt_StackInputData_HlslExpression Hlsl;
		Hlsl.HlslExpression = Expression;
		FNiagaraExt_StackInputValue Value;
		Value.InitializeAs<FNiagaraExt_StackInputData_HlslExpression>(Hlsl);
		UNiagaraExternalEditUtilities::SetStackInputData(Ref, Value, Edit);
		Report(Edit, TEXT("HLSL ") + Label);
	}

	void SetLinked(const FNiagaraExt_StackItemReference& Ref, const FString& Name, const FNiagaraTypeDefinition& Type, FNiagaraExternalEditContext& Edit, const FString& Label)
	{
		FNiagaraExt_StackInputData_Linked Linked;
		Linked.LinkedVariable.Name = *Name;
		Linked.LinkedVariable.Type = Type;
		FNiagaraExt_StackInputValue Value;
		Value.InitializeAs<FNiagaraExt_StackInputData_Linked>(Linked);
		UNiagaraExternalEditUtilities::SetStackInputData(Ref, Value, Edit);
		Report(Edit, TEXT("lien ") + Label);
	}

	void SetDynamic(const FNiagaraExt_StackItemReference& Ref, UNiagaraScript* Dynamic, FNiagaraExternalEditContext& Edit, const FString& Label)
	{
		FNiagaraExt_StackInputData_DynamicInput Dyn;
		Dyn.DynamicInputAsset = Dynamic;
		FNiagaraExt_StackInputValue Value;
		Value.InitializeAs<FNiagaraExt_StackInputData_DynamicInput>(Dyn);
		UNiagaraExternalEditUtilities::SetStackInputData(Ref, Value, Edit);
		Report(Edit, TEXT("dynamique ") + Label);
	}

	void SetEnumByLabel(const FNiagaraExt_StackItemReference& Ref, const UEnum* Enum, const TCHAR* Label, int32 Fallback, FNiagaraExternalEditContext& Edit)
	{
		int32 Index = Fallback;
		for (int32 i = 0; i + 1 < Enum->NumEnums(); ++i)
			if (Enum->GetDisplayNameTextByIndex(i).ToString().Contains(Label)) { Index = i; break; }
		FNiagaraExt_StackInputData_Enum Data;
		Data.Enum = const_cast<UEnum*>(Enum);
		Data.EnumName = *Enum->GetNameStringByIndex(Index);
		FNiagaraExt_StackInputValue Value;
		Value.InitializeAs<FNiagaraExt_StackInputData_Enum>(Data);
		UNiagaraExternalEditUtilities::SetStackInputData(Ref, Value, Edit);
		Report(Edit, FString::Printf(TEXT("énumération %s = %s"), *Ref.InputNameStack.Last().ToString(), Label));
	}

	// Particles.<Var> = élément ExecIndex du tableau utilisateur (dynamic input Select*FromArray, mode Direct Set).
	void SetFromArray(UNiagaraSystem* System, FName Emitter, FName Module, FName Var, UNiagaraScript* Select, const FString& ArrayName, const FNiagaraTypeDefinition& ArrayType)
	{
		const FNiagaraExt_StackItemReference Ref = Input(System, Emitter, TEXT("ParticleSpawnScript"), Module, Var);
		FNiagaraExternalEditContext Edit(System);
		SetDynamic(Ref, Select, Edit, Var.ToString());
		FNiagaraExt_DynamicInputChainRef Chain;
		UNiagaraExternalEditUtilities::GetDynamicInputChain(Ref, Chain, Edit);
		FName ArrayInput;
		const UEnum* Sampling = nullptr;
		for (const FNiagaraExt_DynamicInputChainRef& Child : Chain.Get().Inputs)
		{
			if (Child.Get().Name == TEXT("Array Sampling Mode")) Sampling = Child.Get().Type.GetEnum();
			else if (Child.Get().Type.IsDataInterface()) ArrayInput = Child.Get().Name;
		}
		auto Nested = [&Ref](FName Name) { FNiagaraExt_StackItemReference N = Ref; N.InputNameStack.Add(Name); return N; };
		if (Sampling) SetEnumByLabel(Nested(TEXT("Array Sampling Mode")), Sampling, TEXT("Direct"), 1, Edit);
		if (ArrayInput.IsNone()) { UE_LOG(LogRgParticles, Display, TEXT("RG_NIAGARA erreur : pas d'entrée tableau pour %s"), *Var.ToString()); ++GErrors; return; }
		SetLinked(Nested(ArrayInput), ArrayName, ArrayType, Edit, ArrayName);
		FNiagaraExternalEditContext Refreshed(System);
		SetDynamic(Nested(TEXT("Direct Array Index")), Script(TEXT("/Niagara/DynamicInputs/Execution/ReturnExecIndex.ReturnExecIndex")), Refreshed, TEXT("Direct Array Index"));
	}

	FNiagaraExt_SetParameterEntry Entry(const TCHAR* Name, const FNiagaraTypeDefinition& Type)
	{
		FNiagaraExt_SetParameterEntry E;
		E.Variable.Name = Name;
		E.Variable.Type = Type;
		return E;
	}

	FName AddSet(UNiagaraSystem* System, FName Emitter, const TCHAR* ScriptName, const TArray<FNiagaraExt_SetParameterEntry>& Entries, FNiagaraExternalEditContext& Edit)
	{
		FNiagaraExt_ModuleTopology Module;
		UNiagaraExternalEditUtilities::AddSetParametersModule(FNiagaraExt_StackItemReference(System, Emitter, ScriptName), Entries, Module, Edit);
		Report(Edit, TEXT("AddSetParametersModule"));
		return Module.ModuleName;
	}

	FString Fmt(const FKindRow& Row, FString Text)
	{
		return Text.Replace(TEXT("{K}"), Row.Name);
	}

	FString FadeExpression(const FKindRow& Row)
	{
		const FString Spray = TEXT("({A} < 0.1 ? {A} / 0.1 : {A} < 0.4 ? lerp(1.0, 0.6, ({A} - 0.1) / 0.3) : lerp(0.6, 0.0, ({A} - 0.4) / 0.6))");
		const FString Puff = TEXT("({A} < 0.1 ? {A} / 0.1 : {A} < 0.35 ? lerp(1.0, 0.7, ({A} - 0.1) / 0.25) : {A} < 0.7 ? lerp(0.7, 0.27, ({A} - 0.35) / 0.35) : lerp(0.27, 0.0, saturate(({A} - 0.7) / 0.3)))");
		const FString Plateau = Row.Fade == 1 ? Spray : (Row.Fade == 0 ? Puff : TEXT("1.0"));
		return Plateau.Replace(TEXT("{A}"), TEXT("Particles.NormalizedAge"));
	}

	// Plan 85, prompt 08 : fumée et poussière rendues aussi en volumes hétérogènes (un volume par particule, mêmes attributs que
	// le sprite). Un seul des deux rendus actif : liaisons d'activation sur User.VolumetricSmoke et User.SpriteSmoke.
	struct VolumeLook { const TCHAR* Kind; const TCHAR* Material; };
	const VolumeLook Volumes[] = { { TEXT("Smoke"), TEXT("M_RgNiagaraSmokeVolume") }, { TEXT("Dust"), TEXT("M_RgNiagaraDustVolume") } };
	const TCHAR* VolumeOn = TEXT("User.VolumetricSmoke");
	const TCHAR* SpriteOn = TEXT("User.SpriteSmoke");

	const VolumeLook* FindVolume(const FKindRow& Row)
	{
		for (const VolumeLook& V : Volumes)
			if (FCString::Strcmp(V.Kind, Row.Name) == 0) return &V;
		return nullptr;
	}

	void AddVolumeRenderer(UNiagaraSystem* System, FName Emitter, const VolumeLook& Look)
	{
		FNiagaraExternalEditContext Fresh(System);
		FNiagaraExt_RendererRef Added;
		UNiagaraExternalEditUtilities::AddRenderer(FNiagaraExt_StackItemReference(System, Emitter), UNiagaraVolumeRendererProperties::StaticClass(), Added, Fresh);
		Report(Fresh, TEXT("AddRenderer volume ") + Emitter.ToString());
		FNiagaraExt_StackItemReference Renderer(System, Emitter);
		Renderer.RendererIndex = Added.RendererIndex;
		FNiagaraExt_RendererData Data;
		Data.PropertyValues = FString::Printf(TEXT("{\"Material\":\"%s%s.%s\"}"), MaterialFolder, Look.Material, Look.Material);
		UNiagaraExternalEditUtilities::SetRendererData(Renderer, Data, Fresh);
		Report(Fresh, TEXT("SetRendererData volume ") + Emitter.ToString());
		// Liaisons d'activation et mode particules : hors de l'API externe (non exposés par le schéma), posés sur les propriétés.
		for (const FNiagaraEmitterHandle& Handle : System->GetEmitterHandles())
		{
			if (Handle.GetName() != Emitter) continue;
			for (UNiagaraRendererProperties* Props : Handle.GetEmitterData()->GetRenderers())
			{
				const bool bVolume = Props->IsA<UNiagaraVolumeRendererProperties>();
				if (bVolume)
				{
					UNiagaraVolumeRendererProperties* V = CastChecked<UNiagaraVolumeRendererProperties>(Props);
					V->SourceMode = ENiagaraRendererSourceDataMode::Particles;
					V->UpdateSourceModeDerivates(V->SourceMode, true);
				}
				Props->RendererEnabledBinding.SetValue(bVolume ? VolumeOn : SpriteOn, Props->GetOuterEmitterBase(), Props->GetCurrentSourceMode());
				UE_LOG(LogRgParticles, Display, TEXT("RG_NIAGARA   %s rendu %s activé par %s"), *Emitter.ToString(), *Props->GetClass()->GetName(),
					*Props->RendererEnabledBinding.GetParamMapBindableVariable().GetName().ToString());
			}
		}
	}

	bool BuildEmitter(UNiagaraSystem* System, UNiagaraEmitter* Template, const FKindRow& Row)
	{
		const FName Emitter(*FString::Printf(TEXT("E_%s"), Row.Name));
		FNiagaraExternalEditContext Edit(System);
		FNiagaraExt_EmitterTopology Topology;
		UNiagaraExternalEditUtilities::AddEmitter(Template, Emitter, Topology, Edit);
		Report(Edit, TEXT("AddEmitter ") + Emitter.ToString());
		for (const FNiagaraExt_ScriptStackTopology* Stack : { &Topology.EmitterSpawnScript, &Topology.EmitterUpdateScript, &Topology.ParticleSpawnScript, &Topology.ParticleUpdateScript })
			for (const FNiagaraExt_ModuleTopology& Module : Stack->Modules)
				UE_LOG(LogRgParticles, Display, TEXT("RG_NIAGARA   %s [%s] %s"), *Emitter.ToString(), *Stack->ScriptName.ToString(), *Module.ModuleName.ToString());

		// Émission par lot : le compte de l'image.
		FNiagaraExt_ModuleTopology SpawnModule;
		UNiagaraExternalEditUtilities::AddModule(FNiagaraExt_StackItemReference(System, Emitter, TEXT("EmitterUpdateScript")), Script(TEXT("/Niagara/Modules/Emitter/SpawnPerFrame.SpawnPerFrame")), SpawnModule, Edit);
		Report(Edit, TEXT("AddModule SpawnPerFrame"));
		SetLinked(Input(System, Emitter, TEXT("EmitterUpdateScript"), SpawnModule.ModuleName, TEXT("Spawn Count")), UserName(Row, TEXT("Count")), FNiagaraTypeDefinition::GetIntDef(), Edit, TEXT("Spawn Count"));

		// Apparition : position, vitesse et gabarit venus des tableaux utilisateur.
		TArray<FNiagaraExt_SetParameterEntry> FromArrays = {
			Entry(TEXT("Particles.Position"), FNiagaraTypeDefinition::GetPositionDef()),
			Entry(TEXT("Particles.Velocity"), FNiagaraTypeDefinition::GetVec3Def()),
			Entry(TEXT("Particles.RgExtra"), FNiagaraTypeDefinition::GetVec2Def()) };
		const FName ArraysModule = AddSet(System, Emitter, TEXT("ParticleSpawnScript"), FromArrays, Edit);
		SetFromArray(System, Emitter, ArraysModule, TEXT("Particles.Position"), Script(TEXT("/Niagara/DynamicInputs/Arrays/SelectPositionFromArray.SelectPositionFromArray")), UserName(Row, TEXT("Positions")), FNiagaraTypeDefinition(UNiagaraDataInterfaceArrayPosition::StaticClass()));
		SetFromArray(System, Emitter, ArraysModule, TEXT("Particles.Velocity"), Script(TEXT("/Niagara/DynamicInputs/Arrays/SelectVectorFromArray.SelectVectorFromArray")), UserName(Row, TEXT("Velocities")), FNiagaraTypeDefinition(UNiagaraDataInterfaceArrayFloat3::StaticClass()));
		SetFromArray(System, Emitter, ArraysModule, TEXT("Particles.RgExtra"), Script(TEXT("/Niagara/DynamicInputs/Arrays/SelectVector2DFromArray.SelectVector2DFromArray")), UserName(Row, TEXT("Extra")), FNiagaraTypeDefinition(UNiagaraDataInterfaceArrayFloat2::StaticClass()));

		// Attributs tirés à l'apparition (graine de l'hôte : Extra.y).
		{
			FNiagaraExternalEditContext Fresh(System);
			TArray<FNiagaraExt_SetParameterEntry> Entries = {
				Entry(TEXT("Particles.RgSeed"), FNiagaraTypeDefinition::GetFloatDef()), Entry(TEXT("Particles.Lifetime"), FNiagaraTypeDefinition::GetFloatDef()),
				Entry(TEXT("Particles.RgDamp"), FNiagaraTypeDefinition::GetFloatDef()), Entry(TEXT("Particles.RgScale"), FNiagaraTypeDefinition::GetFloatDef()),
				Entry(TEXT("Particles.RgShade"), FNiagaraTypeDefinition::GetFloatDef()) };
			if (Row.Shape == 0) Entries.Add(Entry(TEXT("Particles.SpriteRotation"), FNiagaraTypeDefinition::GetFloatDef()));
			const FName Module = AddSet(System, Emitter, TEXT("ParticleSpawnScript"), Entries, Fresh);
			auto In = [&](const TCHAR* Name) { return Input(System, Emitter, TEXT("ParticleSpawnScript"), Module, Name); };
			SetHlsl(In(TEXT("Particles.RgSeed")), TEXT("frac(Particles.RgExtra.y * 16777216.0 * 0.61803398875)"), Fresh, TEXT("RgSeed"));
			SetHlsl(In(TEXT("Particles.Lifetime")), Fmt(Row, TEXT("max(0.05, User.{K}_Life * (1.0 + (rand(1.0) * 2.0 - 1.0) * User.{K}_LifeRandom))")), Fresh, TEXT("Lifetime"));
			SetHlsl(In(TEXT("Particles.RgDamp")), Fmt(Row, TEXT("lerp(User.{K}_Damping.x, User.{K}_Damping.y, rand(1.0))")), Fresh, TEXT("RgDamp"));
			SetHlsl(In(TEXT("Particles.RgScale")), Row.Shape == 2 ? FString(TEXT("Particles.RgExtra.x")) : Fmt(Row, TEXT("lerp(User.{K}_Scale.x, User.{K}_Scale.y, frac(Particles.RgSeed * 7.13))")), Fresh, TEXT("RgScale"));
			SetHlsl(In(TEXT("Particles.RgShade")), Fmt(Row, TEXT("lerp(User.{K}_Shade.x, User.{K}_Shade.y, frac(Particles.RgSeed * 3.7))")), Fresh, TEXT("RgShade"));
			if (Row.Shape == 0) SetHlsl(In(TEXT("Particles.SpriteRotation")), TEXT("(frac(Particles.RgSeed * 11.3) * 2.0 - 1.0) * 180.0"), Fresh, TEXT("SpriteRotation"));
		}

		// Mise à jour : gravité et amortissement, collision (profondeur de scène), intégration, puis taille et couleur.
		{
			FNiagaraExternalEditContext Fresh(System);
			TArray<FNiagaraExt_SetParameterEntry> Entries = { Entry(TEXT("Particles.Velocity"), FNiagaraTypeDefinition::GetVec3Def()) };
			if (Row.Collides) { Entries.Add(Entry(TEXT("Particles.RgRestitution"), FNiagaraTypeDefinition::GetFloatDef())); Entries.Add(Entry(TEXT("Particles.RgFriction"), FNiagaraTypeDefinition::GetFloatDef())); }
			const FName Module = AddSet(System, Emitter, TEXT("ParticleUpdateScript"), Entries, Fresh);
			if (Row.Collides)
			{
				SetHlsl(Input(System, Emitter, TEXT("ParticleUpdateScript"), Module, TEXT("Particles.RgRestitution")), Fmt(Row, TEXT("User.{K}_Collision.x")), Fresh, TEXT("Restitution"));
				SetHlsl(Input(System, Emitter, TEXT("ParticleUpdateScript"), Module, TEXT("Particles.RgFriction")), Fmt(Row, TEXT("User.{K}_Collision.y")), Fresh, TEXT("Friction"));
			}
			const bool bSmoke = FCString::Strcmp(Row.Name, TEXT("Smoke")) == 0;
			SetHlsl(Input(System, Emitter, TEXT("ParticleUpdateScript"), Module, TEXT("Particles.Velocity")),
				bSmoke ? SmokeVelocityExpression() : Fmt(Row, TEXT("(Particles.Velocity + float3(0.0, 0.0, User.{K}_Gravity * Engine.DeltaTime)) * exp(-Particles.RgDamp * Engine.DeltaTime)")), Fresh, TEXT("Velocity"));
		}
		if (Row.Collides)
		{
			FNiagaraExternalEditContext Fresh(System);
			FNiagaraExt_ModuleTopology Collision;
			UNiagaraExternalEditUtilities::AddModule(FNiagaraExt_StackItemReference(System, Emitter, TEXT("ParticleUpdateScript")), Script(TEXT("/Niagara/Modules/Collision/Collision.Collision")), Collision, Fresh);
			Report(Fresh, TEXT("AddModule Collision"));
			for (const FNiagaraExt_StackInputTopology& In : Collision.Inputs)
			{
				const FString Name = In.Name.ToString();
				UE_LOG(LogRgParticles, Display, TEXT("RG_NIAGARA   Collision entrée %s (%s) visible=%d éditable=%d"), *Name, *In.Type.GetName(), In.bIsVisible, In.bIsEditable);
				if (!In.bIsEditable) continue;
				FNiagaraExt_StackItemReference Ref = Input(System, Emitter, TEXT("ParticleUpdateScript"), Collision.ModuleName, In.Name);
				if (Name == TEXT("CPU Collision Type") && In.Type.GetEnum())
				{
					for (int32 i = 0; i + 1 < In.Type.GetEnum()->NumEnums(); ++i) UE_LOG(LogRgParticles, Display, TEXT("RG_NIAGARA     CPU Collision Type %d = %s"), i, *In.Type.GetEnum()->GetDisplayNameTextByIndex(i).ToString());
					SetEnumByLabel(Ref, In.Type.GetEnum(), TEXT("Trace"), 0, Fresh);
				}
				// Réglage ParticleCollision (plan 82) : 0 coupe la collision en profondeur de scène, 1 et 2 l'activent.
				else if (Name == TEXT("Module.EnableMaxCollisionCount"))
					{
						// Condition d'édition en ligne : seule une valeur locale booléenne est acceptée (ni lien, ni HLSL).
						FNiagaraExt_StackInputValue Off;
						Off.InitializeAs<FNiagaraBool>(FNiagaraBool{false});
						UNiagaraExternalEditUtilities::SetStackInputData(Ref, Off, Fresh);
						Report(Fresh, TEXT("valeur locale ") + Name);
					}
					else if (Name == TEXT("Collision Enabled")) SetLinked(Ref, TEXT("User.ParticleCollisionOn"), FNiagaraTypeDefinition::GetBoolDef(), Fresh, Name);   // condition d'édition en ligne : booléen exigé, pas de HLSL
				else if (Name == TEXT("Restitution")) SetLinked(Ref, TEXT("Particles.RgRestitution"), FNiagaraTypeDefinition::GetFloatDef(), Fresh, Name);
				else if (Name == TEXT("Friction")) SetLinked(Ref, TEXT("Particles.RgFriction"), FNiagaraTypeDefinition::GetFloatDef(), Fresh, Name);
			}
		}
		{
			FNiagaraExternalEditContext Fresh(System);
			FNiagaraExt_ModuleTopology Solve;
			UNiagaraExternalEditUtilities::AddModule(FNiagaraExt_StackItemReference(System, Emitter, TEXT("ParticleUpdateScript")), Script(TEXT("/Niagara/Modules/Solvers/SolveForcesAndVelocity.SolveForcesAndVelocity")), Solve, Fresh);
			Report(Fresh, TEXT("AddModule SolveForcesAndVelocity"));
		}
		const VolumeLook* Volume = FindVolume(Row);
		{
			FNiagaraExternalEditContext Fresh(System);
			TArray<FNiagaraExt_SetParameterEntry> Entries = { Entry(TEXT("Particles.SpriteSize"), FNiagaraTypeDefinition::GetVec2Def()), Entry(TEXT("Particles.Color"), FNiagaraTypeDefinition::GetColorDef()) };
			if (Volume)
			{
				Entries.Add(Entry(TEXT("Particles.VolumeWorldSpaceSize"), FNiagaraTypeDefinition::GetVec3Def()));
				Entries.Add(Entry(TEXT("Particles.VolumeRotation"), FNiagaraTypeDefinition::GetQuatDef()));
			}
			const FName Module = AddSet(System, Emitter, TEXT("ParticleUpdateScript"), Entries, Fresh);
			const FString Curve = Fmt(Row, TEXT("(Particles.NormalizedAge < User.{K}_SizeCurve.y ? lerp(User.{K}_SizeCurve.x, User.{K}_SizeCurve.z, Particles.NormalizedAge / max(User.{K}_SizeCurve.y, 0.0001)) : lerp(User.{K}_SizeCurve.z, User.{K}_SizeCurve.w, (Particles.NormalizedAge - User.{K}_SizeCurve.y) / max(1.0 - User.{K}_SizeCurve.y, 0.0001)))"));
			const FString Size = Fmt(Row, TEXT("User.{K}_Size * Particles.RgScale * ")) + Curve;
			const FString Alpha = Fmt(Row, TEXT("User.{K}_Color.a * User.{K}_Fade.x * ")) + FadeExpression(Row);
			SetHlsl(Input(System, Emitter, TEXT("ParticleUpdateScript"), Module, TEXT("Particles.SpriteSize")), TEXT("float2(1.0, 1.0) * ") + Size, Fresh, TEXT("SpriteSize"));
			SetHlsl(Input(System, Emitter, TEXT("ParticleUpdateScript"), Module, TEXT("Particles.Color")),
				Fmt(Row, TEXT("float4(User.{K}_Color.rgb * Particles.RgShade, ")) + Alpha + TEXT(")"), Fresh, TEXT("Color"));
			if (Volume)
			{
				// Volume : diamètre du sprite ; opacité du sprite portée par la rotation autour de Z, (1 - opacité) × 90° (M_Rg*Volume la relit).
				SetHlsl(Input(System, Emitter, TEXT("ParticleUpdateScript"), Module, TEXT("Particles.VolumeWorldSpaceSize")), TEXT("float3(1.0, 1.0, 1.0) * ") + Size, Fresh, TEXT("VolumeWorldSpaceSize"));
				SetHlsl(Input(System, Emitter, TEXT("ParticleUpdateScript"), Module, TEXT("Particles.VolumeRotation")),
					TEXT("float4(0.0, 0.0, sin((1.0 - saturate(") + Alpha + TEXT(")) * 0.78539816), cos((1.0 - saturate(") + Alpha + TEXT(")) * 0.78539816))"), Fresh, TEXT("VolumeRotation"));
			}
		}

		// Renderer : matériau selon Lit et Shape (sprite face caméra ; aligné sur la vitesse pour Shape 1 et 2).
		{
			FNiagaraExternalEditContext Fresh(System);
			FNiagaraExt_StackItemReference Renderer(System, Emitter);
			Renderer.RendererIndex = 0;
			FNiagaraExt_RendererData Data;
			UNiagaraExternalEditUtilities::GetRendererData(Renderer, Data, Fresh);
			const FString Material = FCString::Strcmp(Row.Name, TEXT("Smoke")) == 0 ? TEXT("M_RgNiagaraTireSmoke")
				: Row.Shape == 0 ? (Row.Lit ? TEXT("M_RgNiagaraPuffLit") : TEXT("M_RgNiagaraPuff")) : TEXT("M_RgNiagaraGrain");
			FString Json = FString::Printf(TEXT("{\"Material\":\"%s%s.%s\""), MaterialFolder, *Material, *Material);
			if (Row.Shape != 0) Json += TEXT(",\"Alignment\":\"VelocityAligned\",\"FacingMode\":\"FaceCamera\"");
			Data.PropertyValues = Json + TEXT("}");
			UNiagaraExternalEditUtilities::SetRendererData(Renderer, Data, Fresh);
			Report(Fresh, TEXT("SetRendererData ") + Emitter.ToString());
		}
		if (Volume) AddVolumeRenderer(System, Emitter, *Volume);
		// Bornes fixes ±200 m (contrat) : le composant porte les bouffées loin de son origine.
		{
			FNiagaraExternalEditContext Fresh(System);
			FNiagaraExt_EmitterData Data;
			Data.PropertyValues = TEXT("{\"CalculateBoundsMode\":\"Fixed\",\"FixedBounds\":{\"Min\":{\"X\":-20000,\"Y\":-20000,\"Z\":-20000},\"Max\":{\"X\":20000,\"Y\":20000,\"Z\":20000}}}");
			UNiagaraExternalEditUtilities::SetEmitterData(FNiagaraExt_StackItemReference(System, Emitter), Data, Fresh);
			Report(Fresh, TEXT("SetEmitterData bornes ") + Emitter.ToString());
		}
		return true;
	}

	bool CompileOk(UNiagaraSystem* System, FNiagaraExternalEditContext& Edit)
	{
		FNiagaraExt_SystemCompileState State;
		UNiagaraExternalEditUtilities::GetSystemCompileState(System, State, Edit);
		UE_LOG(LogRgParticles, Display, TEXT("RG_NIAGARA compilation : statut=%d erreurs=%d avertissements=%d en cours=%d"), (int32)State.AggregateStatus, State.bHasErrors, State.bHasWarnings, State.bIsCompiling);
		if (State.bHasErrors || State.bHasWarnings)
		{
			FString Json;
			FJsonObjectConverter::UStructToJsonObjectString(State, Json, 0, 0, 0, nullptr, false);
			UE_LOG(LogRgParticles, Display, TEXT("RG_NIAGARA compilation détail : %s"), *Json.Left(6000));
		}
		return !State.bHasErrors;
	}

	bool Save(UObject* Asset)
	{
		UPackage* Package = Asset->GetOutermost();
		const FString File = FPackageName::LongPackageNameToFilename(Package->GetName(), FPackageName::GetAssetPackageExtension());
		FSavePackageArgs Args;
		Args.TopLevelFlags = RF_Public | RF_Standalone;
		return UPackage::SavePackage(Package, Asset, *File, Args);
	}
}

int32 URgBuildNiagaraCommandlet::BuildParticles()
{
	GErrors = 0;
	FNiagaraExternalEditContext Context;
	const FString Full = FString(SystemPath) / SystemName;
	IFileManager::Get().Delete(*FPackageName::LongPackageNameToFilename(Full, FPackageName::GetAssetPackageExtension()), false, true, true);
	UNiagaraSystem* System = UNiagaraExternalEditUtilities::CreateNiagaraSystem(SystemName, SystemPath, nullptr, Context);
	Report(Context, TEXT("CreateNiagaraSystem"));
	if (!System) { UE_LOG(LogRgParticles, Display, TEXT("RG_NIAGARA échec : système non créé")); return 1; }
	UNiagaraEmitter* Template = LoadObject<UNiagaraEmitter>(nullptr, TEXT("/Niagara/DefaultAssets/Templates/Emitters/Minimal.Minimal"));
	if (!Template) { UE_LOG(LogRgParticles, Display, TEXT("RG_NIAGARA échec : modèle d'émetteur absent")); return 1; }

	FNiagaraExternalEditContext Edit(System);
	int32 Built = 0;
	AddUser(System, TEXT("User.ParticleCollision"), FNiagaraTypeDefinition::GetIntDef(), Val(FNiagaraInt32{2}), Edit);
	AddUser(System, TEXT("User.ParticleCollisionOn"), FNiagaraTypeDefinition::GetBoolDef(), Val(FNiagaraBool{true}), Edit);
	AddUser(System, VolumeOn, FNiagaraTypeDefinition::GetBoolDef(), Val(FNiagaraBool{false}), Edit);
	AddUser(System, SpriteOn, FNiagaraTypeDefinition::GetBoolDef(), Val(FNiagaraBool{true}), Edit);
	AddUser(System, SmokeAir, FNiagaraTypeDefinition::GetVec3Def(), Val(FVector::ZeroVector), Edit);
	AddUser(System, SmokeTurbulence, FNiagaraTypeDefinition::GetFloatDef(), Val(FNiagaraFloat{0.f}), Edit);
	AddUser(System, SmokeCarPosition, FNiagaraTypeDefinition::GetPositionDef(), Val(FNiagaraPosition(ForceInitToZero)), Edit);
	AddUser(System, SmokeCarVelocity, FNiagaraTypeDefinition::GetVec3Def(), Val(FVector::ZeroVector), Edit);
	AddUser(System, SmokeWake, FNiagaraTypeDefinition::GetFloatDef(), Val(FNiagaraFloat{0.f}), Edit);
	for (const FKindRow& Row : Kinds)
	{
		AddUser(System, UserName(Row, TEXT("Life")), FNiagaraTypeDefinition::GetFloatDef(), Val(FNiagaraFloat{Row.Life}), Edit);
		AddUser(System, UserName(Row, TEXT("LifeRandom")), FNiagaraTypeDefinition::GetFloatDef(), Val(FNiagaraFloat{Row.LifeRandom}), Edit);
		AddUser(System, UserName(Row, TEXT("Gravity")), FNiagaraTypeDefinition::GetFloatDef(), Val(FNiagaraFloat{Row.Gravity * 100.f}), Edit);
		AddUser(System, UserName(Row, TEXT("Damping")), FNiagaraTypeDefinition::GetVec2Def(), Val(FVector2D(Row.DampMin, Row.DampMax)), Edit);
		AddUser(System, UserName(Row, TEXT("Size")), FNiagaraTypeDefinition::GetFloatDef(), Val(FNiagaraFloat{Row.BaseM * 100.f}), Edit);
		AddUser(System, UserName(Row, TEXT("Scale")), FNiagaraTypeDefinition::GetVec2Def(), Val(FVector2D(Row.ScaleMin, Row.ScaleMax)), Edit);
		AddUser(System, UserName(Row, TEXT("SizeCurve")), FNiagaraTypeDefinition::GetVec4Def(), Val(FVector4(Row.SizeStart, Row.SizeMidT, Row.SizeMid, Row.SizeEnd)), Edit);
		AddUser(System, UserName(Row, TEXT("Fade")), FNiagaraTypeDefinition::GetVec2Def(), Val(FVector2D(Row.Opacity, Row.Fade)), Edit);
		AddUser(System, UserName(Row, TEXT("Shade")), FNiagaraTypeDefinition::GetVec2Def(), Val(FVector2D(Row.ShadeMin, Row.ShadeMax)), Edit);
		AddUser(System, UserName(Row, TEXT("Collision")), FNiagaraTypeDefinition::GetVec2Def(), Val(FVector2D(Row.Restitution, Row.Friction)), Edit);
		AddUser(System, UserName(Row, TEXT("Color")), FNiagaraTypeDefinition::GetColorDef(), Val(FLinearColor(Row.R, Row.G, Row.B, 1.f)), Edit);
		AddUser(System, UserName(Row, TEXT("Count")), FNiagaraTypeDefinition::GetIntDef(), Val(FNiagaraInt32{0}), Edit);
		AddArray(System, UserName(Row, TEXT("Positions")), UNiagaraDataInterfaceArrayPosition::StaticClass(), Edit);
		AddArray(System, UserName(Row, TEXT("Velocities")), UNiagaraDataInterfaceArrayFloat3::StaticClass(), Edit);
		AddArray(System, UserName(Row, TEXT("Extra")), UNiagaraDataInterfaceArrayFloat2::StaticClass(), Edit);
		if (BuildEmitter(System, Template, Row)) ++Built;
	}
	System->RequestCompile(false);
	System->WaitForCompilationComplete(true, true);
	const bool bCompiled = CompileOk(System, Edit);
	const bool bSaved = Save(System);
	UE_LOG(LogRgParticles, Display, TEXT("RG_NIAGARA construit %d émetteurs (erreurs d'édition %d, sauvegarde %d)"), Built, GErrors, bSaved ? 1 : 0);
	return (Built == UE_ARRAY_COUNT(Kinds) && GErrors == 0 && bCompiled && bSaved) ? 0 : 1;
}

int32 URgBuildNiagaraCommandlet::VerifyParticles()
{
	const FString Full = FString(SystemPath) / SystemName;
	UNiagaraSystem* System = LoadObject<UNiagaraSystem>(nullptr, *(Full + TEXT(".") + SystemName));
	if (!System) { UE_LOG(LogRgParticles, Display, TEXT("RG_NIAGARA vérification : %s absent"), *Full); return 1; }
	FNiagaraExternalEditContext Edit(System);
	FNiagaraExt_SystemSummary Summary;
	UNiagaraExternalEditUtilities::GetSystemSummary(System, Summary, Edit);
	TArray<FNiagaraVariable> Exposed;
	System->GetExposedParameters().GetParameters(Exposed);
	int32 Missing = 0, Emitters = 0;
	for (const FKindRow& Row : Kinds)
	{
		const FName Emitter(*FString::Printf(TEXT("E_%s"), Row.Name));
		const bool bFound = Summary.Emitters.ContainsByPredicate([&](const FNiagaraExt_EmitterSummary& S) { return S.EmitterName == Emitter; });
		if (bFound) ++Emitters; else { ++Missing; UE_LOG(LogRgParticles, Display, TEXT("RG_NIAGARA manquant : émetteur %s"), *Emitter.ToString()); }
		for (const TCHAR* Suffix : ParamSuffixes)
		{
			const FName Name(*UserName(Row, Suffix));
			if (!Exposed.ContainsByPredicate([&](const FNiagaraVariable& V) { return V.GetName() == Name; })) { ++Missing; UE_LOG(LogRgParticles, Display, TEXT("RG_NIAGARA manquant : paramètre %s"), *Name.ToString()); }
		}
	}
	if (!CompileOk(System, Edit)) ++Missing;
	{
		FNiagaraExt_EmitterData Data;
		UNiagaraExternalEditUtilities::GetEmitterData(FNiagaraExt_StackItemReference(System, TEXT("E_Smoke")), Data, Edit);
		FString Compact;
		for (const FString& Line : TArray<FString>{ TEXT("CalculateBoundsMode"), TEXT("SimTarget"), TEXT("bLocalSpace") })
		{
			const int32 At = Data.PropertyValues.Find(*Line);
			if (At != INDEX_NONE) Compact += Data.PropertyValues.Mid(At, 40).Replace(LINE_TERMINATOR, TEXT(" ")) + TEXT(" | ");
		}
		const int32 Bounds = Data.PropertyValues.Find(TEXT("FixedBounds"));
		UE_LOG(LogRgParticles, Display, TEXT("RG_NIAGARA émetteur E_Smoke : %s bornes : %s"), *Compact, Bounds == INDEX_NONE ? TEXT("absentes") : *Data.PropertyValues.Mid(Bounds, 160).Replace(LINE_TERMINATOR, TEXT(" ")));
	}
	for (const TCHAR* Probe : { TEXT("Smoke"), TEXT("Grain") })
	{
		FNiagaraExt_StackItemReference Renderer(System, *FString::Printf(TEXT("E_%s"), Probe));
		Renderer.RendererIndex = 0;
		FNiagaraExt_RendererData Data;
		UNiagaraExternalEditUtilities::GetRendererData(Renderer, Data, Edit);
		UE_LOG(LogRgParticles, Display, TEXT("RG_NIAGARA rendu E_%s : %s"), Probe, *Data.PropertyValues.Left(1500));
	}
	for (const TCHAR* Name : SmokeParams)
		if (!Exposed.ContainsByPredicate([&](const FNiagaraVariable& V) { return V.GetName() == FName(Name); })) { ++Missing; UE_LOG(LogRgParticles, Display, TEXT("RG_NIAGARA manquant : paramètre %s"), Name); }
	for (const TCHAR* Name : { VolumeOn, SpriteOn })
		if (!Exposed.ContainsByPredicate([&](const FNiagaraVariable& V) { return V.GetName() == FName(Name); })) { ++Missing; UE_LOG(LogRgParticles, Display, TEXT("RG_NIAGARA manquant : paramètre %s"), Name); }
	for (const VolumeLook& Look : Volumes)
	{
		const FName Emitter(*FString::Printf(TEXT("E_%s"), Look.Kind));
		int32 Found = 0;
		for (const FNiagaraEmitterHandle& Handle : System->GetEmitterHandles())
		{
			if (Handle.GetName() != Emitter) continue;
			for (UNiagaraRendererProperties* Props : Handle.GetEmitterData()->GetRenderers())
			{
				const UNiagaraVolumeRendererProperties* V = Cast<UNiagaraVolumeRendererProperties>(Props);
				const FName Binding = Props->RendererEnabledBinding.GetParamMapBindableVariable().GetName();
				const bool bOk = Binding == FName(V ? VolumeOn : SpriteOn) && (!V || (V->Material && V->Material->GetName() == Look.Material));
				if (V) ++Found;
				if (!bOk) ++Missing;
				UE_LOG(LogRgParticles, Display, TEXT("RG_NIAGARA %s rendu %s : activé par %s, mode %d, matériau %s%s"), *Emitter.ToString(), *Props->GetClass()->GetName(),
					*Binding.ToString(), (int32)Props->GetCurrentSourceMode(), V ? *GetNameSafe(V->Material) : TEXT("-"), bOk ? TEXT("") : TEXT(" (manquant : attendu autrement)"));
			}
		}
		if (Found != 1) { ++Missing; UE_LOG(LogRgParticles, Display, TEXT("RG_NIAGARA manquant : rendu de volume de %s (%d)"), *Emitter.ToString(), Found); }
	}
	UE_LOG(LogRgParticles, Display, TEXT("RG_NIAGARA vérifié %d émetteurs, %d paramètres utilisateur attendus, %d manquant(s)"), Emitters, (int32)(UE_ARRAY_COUNT(Kinds) * UE_ARRAY_COUNT(ParamSuffixes)), Missing);
	return Missing == 0 ? 0 : 1;
}
