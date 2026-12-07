#include "RgBuildNiagaraCommandlet.h"

#include "AssetRegistry/AssetRegistryModule.h"
#include "JsonObjectConverter.h"
#include "Engine/Engine.h"
#include "Engine/World.h"
#include "NiagaraComponent.h"
#include "NiagaraDataInterfaceArrayFloat.h"
#include "NiagaraDataInterfaceArrayFunctionLibrary.h"
#include "NiagaraDataSetAccessor.h"
#include "NiagaraEmitterInstance.h"
#include "NiagaraFunctionLibrary.h"
#include "NiagaraSystemInstance.h"
#include "NiagaraSystemInstanceController.h"
#include "NiagaraEmitter.h"
#include "NiagaraExternalSystemEditorUtilities.h"
#include "NiagaraScript.h"
#include "NiagaraSystem.h"
#include "NiagaraTypes.h"
#include "Containers/Ticker.h"
#include "UObject/Package.h"
#include "Misc/PackageName.h"
#include "UObject/SavePackage.h"

DEFINE_LOG_CATEGORY_STATIC(LogRgNiagara, Log, All);

namespace
{
	const TCHAR* ProbePath = TEXT("/Game/Generated/Niagara");
	const TCHAR* ProbeName = TEXT("NS_RgProbe");

	void Report(const FNiagaraExternalEditContext& Context, const TCHAR* Step)
	{
		UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA %s : %d erreur(s)"), Step, Context.Errors.Num());
		for (const FText& Error : Context.Errors) UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA   %s : %s"), Step, *Error.ToString());
	}

	template <typename T>
	void Dump(const TCHAR* Label, const T& Value)
	{
		FString Json;
		FJsonObjectConverter::UStructToJsonObjectString(Value, Json, 0, 0, 0, nullptr, false);
		UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA %s %s"), Label, *Json.Left(3000));
	}

	bool Save(UObject* Asset)
	{
		UPackage* Package = Asset->GetOutermost();
		const FString File = FPackageName::LongPackageNameToFilename(Package->GetName(), FPackageName::GetAssetPackageExtension());
		FSavePackageArgs Args;
		Args.TopLevelFlags = RF_Public | RF_Standalone;
		return UPackage::SavePackage(Package, Asset, *File, Args);
	}

	void DumpStack(const FNiagaraExt_ScriptStackTopology& Stack)
	{
		for (const FNiagaraExt_ModuleTopology& Module : Stack.Modules)
		{
			FString Inputs;
			for (const FNiagaraExt_StackInputTopology& Input : Module.Inputs) Inputs += FString::Printf(TEXT(" %s(%s%s%s)"), *Input.Name.ToString(), *Input.Type.GetName(), Input.bIsVisible ? TEXT("") : TEXT(",caché"), Input.bIsDynamic ? TEXT(",dyn") : TEXT(""));
			UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA   [%s] %s :%s"), *Stack.ScriptName.ToString(), *Module.ModuleName.ToString(), *Inputs);
		}
	}

	void DumpTopology(const FNiagaraExt_EmitterTopology& Topology)
	{
		UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA topologie %s sim=%d rendus=%d"), *Topology.EmitterName.ToString(), (int32)Topology.SimTarget, Topology.Renderers.Num());
		DumpStack(Topology.EmitterSpawnScript);
		DumpStack(Topology.EmitterUpdateScript);
		DumpStack(Topology.ParticleSpawnScript);
		DumpStack(Topology.ParticleUpdateScript);
	}

	FNiagaraExt_UserVariable FloatVar(const TCHAR* Name, float Value)
	{
		FNiagaraExt_UserVariable Var;
		Var.Name = Name;
		Var.Type = FNiagaraTypeDefinition::GetFloatDef();
		FNiagaraFloat Float;
		Float.Value = Value;
		Var.DefaultValue.InitializeAs<FNiagaraFloat>(Float);
		return Var;
	}
}

URgBuildNiagaraCommandlet::URgBuildNiagaraCommandlet()
{
	IsClient = false;
	IsEditor = true;
	IsServer = false;
	LogToConsole = true;
}

int32 URgBuildNiagaraCommandlet::Verify(const FString& Full)
{
	UNiagaraSystem* System = LoadObject<UNiagaraSystem>(nullptr, *(Full + TEXT(".") + ProbeName));
	if (!System) { UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA rechargement : absent")); return 1; }
	FNiagaraExternalEditContext Edit(System);
	FNiagaraExt_SystemSummary Summary;
	UNiagaraExternalEditUtilities::GetSystemSummary(System, Summary, Edit);
	Report(Edit, TEXT("rechargement"));
	for (const FNiagaraExt_UserVariable& Var : Summary.UserVariables) UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA rechargé paramètre %s (%s)"), *Var.Name.ToString(), *Var.Type.GetName());
	TArray<FNiagaraVariable> Exposed;
	System->GetExposedParameters().GetParameters(Exposed);
	for (const FNiagaraVariable& Var : Exposed) UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA rechargé exposé %s (%s)"), *Var.GetName().ToString(), *Var.GetType().GetName());
	for (const FNiagaraExt_EmitterSummary& Emitter : Summary.Emitters)
	{
		UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA rechargé émetteur %s sim=%d rendus=%d"), *Emitter.EmitterName.ToString(), (int32)Emitter.SimTarget, Emitter.RendererClasses.Num());
		FNiagaraExt_EmitterTopology Topology;
		UNiagaraExternalEditUtilities::GetEmitterTopology(FNiagaraExt_StackItemReference(System, Emitter.EmitterName), Topology, Edit);
		DumpTopology(Topology);
		FNiagaraExt_ModuleInputValues Values;
		UNiagaraExternalEditUtilities::GetModuleInputValues(FNiagaraExt_StackItemReference(System, Emitter.EmitterName, TEXT("EmitterUpdateScript"), TEXT("SpawnPerFrame")), Values, Edit);
		for (const FNiagaraExt_StackInputValueEntry& Entry : Values.Inputs)
		{
			FString Text = Entry.Value.GetScriptStruct() ? Entry.Value.GetScriptStruct()->GetName() : TEXT("vide");
			if (const FNiagaraExt_StackInputData_Linked* Linked = Entry.Value.GetPtr<FNiagaraExt_StackInputData_Linked>()) Text += TEXT(" -> ") + Linked->LinkedVariable.Name.ToString();
			if (const FNiagaraBool* Bool = Entry.Value.GetPtr<FNiagaraBool>()) Text += FString::Printf(TEXT(" = %d"), Bool->GetValue());
			if (const FNiagaraInt32* Int = Entry.Value.GetPtr<FNiagaraInt32>()) Text += FString::Printf(TEXT(" = %d"), Int->Value);
			if (const FNiagaraFloat* Float = Entry.Value.GetPtr<FNiagaraFloat>()) Text += FString::Printf(TEXT(" = %g"), Float->Value);
			UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA valeur SpawnPerFrame %s : %s"), *Entry.Name.ToString(), *Text);
		}
		for (const FNiagaraExt_ModuleTopology& Module : Topology.ParticleSpawnScript.Modules)
			if (Module.bIsSetParametersModule)
			{
				FNiagaraExt_StackItemReference Ref(System, Emitter.EmitterName, TEXT("ParticleSpawnScript"), Module.ModuleName);
				Ref.InputNameStack.Add(TEXT("Particles.Position"));
				FNiagaraExt_DynamicInputChainRef Chain;
				UNiagaraExternalEditUtilities::GetDynamicInputChain(Ref, Chain, Edit);
				Report(Edit, TEXT("chaîne rechargée"));
				for (const FNiagaraExt_DynamicInputChainRef& Child : Chain.Get().Inputs)
				{
					const FNiagaraExt_StackInputValue& V = Child.Get().Value;
					FString Text = V.GetScriptStruct() ? V.GetScriptStruct()->GetName() : TEXT("vide");
					if (const FNiagaraExt_StackInputData_Linked* Linked = V.GetPtr<FNiagaraExt_StackInputData_Linked>()) Text += TEXT(" -> ") + Linked->LinkedVariable.Name.ToString();
					if (const FNiagaraExt_StackInputData_Enum* En = V.GetPtr<FNiagaraExt_StackInputData_Enum>()) Text += TEXT(" = ") + En->DisplayName.ToString();
					if (const FNiagaraExt_StackInputData_DynamicInput* Di = V.GetPtr<FNiagaraExt_StackInputData_DynamicInput>()) Text += TEXT(" = ") + GetNameSafe(Di->DynamicInputAsset);
					UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA   position %s : %s"), *Child.Get().Name.ToString(), *Text);
				}
			}
		FNiagaraExt_EmitterData Data;
		UNiagaraExternalEditUtilities::GetEmitterData(FNiagaraExt_StackItemReference(System, Emitter.EmitterName), Data, Edit);
		UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA données émetteur %s"), *Data.PropertyValues.Left(1500));
	}
	return 0;
}

int32 URgBuildNiagaraCommandlet::Feed(const FString& Full)
{
	UNiagaraSystem* System = LoadObject<UNiagaraSystem>(nullptr, *(Full + TEXT(".") + ProbeName));
	if (!System) { UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA alimentation : système absent")); return 1; }
	System->WaitForCompilationComplete(true, true);
	UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA système prêt=%d valide=%d"), System->IsReadyToRun(), System->IsValid());
	UWorld* World = UWorld::CreateWorld(EWorldType::Game, false);
	FWorldContext& Context = GEngine->CreateNewWorldContext(EWorldType::Game);
	Context.SetCurrentWorld(World);
	World->InitializeActorsForPlay(FURL());
	World->BeginPlay();
	UNiagaraComponent* Component = UNiagaraFunctionLibrary::SpawnSystemAtLocation(World, System, FVector::ZeroVector, FRotator::ZeroRotator, FVector::OneVector, false, true, ENCPoolMethod::None, false);
	if (!Component) { UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA alimentation : composant non créé")); return 1; }
	Component->Activate(true);
	UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA activation explicite : actif=%d"), Component->IsActive());
	const FName PositionsName(TEXT("User.Probe_Positions"));
	const FName CountName(TEXT("User.Probe_Count"));

	auto Frame = [&](const TCHAR* Label, int32 Count, const TArray<FVector>* Positions)
	{
		if (Positions)
		{
			UNiagaraDataInterfaceArrayFunctionLibrary::SetNiagaraArrayPosition(Component, PositionsName, *Positions);
			UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA   tableau relu (User.) : %d"), UNiagaraDataInterfaceArrayFunctionLibrary::GetNiagaraArrayPosition(Component, PositionsName).Num());
			UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA   tableau relu (sans User.) : %d"), UNiagaraDataInterfaceArrayFunctionLibrary::GetNiagaraArrayPosition(Component, FName(TEXT("Probe_Positions"))).Num());
		}
		Component->SetVariableInt(CountName, Count);
		{
			TArray<FNiagaraVariable> Over;
			Component->GetOverrideParameters().GetParameters(Over);
			FString List;
			for (const FNiagaraVariable& Var : Over)
			{
				List += FString::Printf(TEXT(" %s"), *Var.GetName().ToString());
				if (Var.GetType() == FNiagaraTypeDefinition::GetIntDef()) List += FString::Printf(TEXT("=%d"), Component->GetOverrideParameters().GetParameterValue<int32>(Var));
			}
			UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA   surcharges :%s"), *List);
		}
		World->Tick(LEVELTICK_All, 1.f / 60.f);
		Component->AdvanceSimulation(1, 1.f / 60.f);
		if (FNiagaraSystemInstanceControllerPtr Waiting = Component->GetSystemInstanceController())
			if (FNiagaraSystemInstance* Pending = Waiting->GetSystemInstance_Unsafe()) Pending->WaitForConcurrentTickAndFinalize(true);
		int32 Alive = -1;
		FString Sample;
		if (FNiagaraSystemInstanceControllerPtr Controller = Component->GetSystemInstanceController())
			if (FNiagaraSystemInstance* Instance = Controller->GetSystemInstance_Unsafe())
			{
				UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA   instance âge=%.3f état=%d émetteurs=%d attente-apparition=%d"), Instance->GetAge(), (int32)Instance->GetActualExecutionState(), Instance->GetEmitters().Num(), Instance->IsPendingSpawn());
				for (const FNiagaraEmitterInstanceRef& Emitter : Instance->GetEmitters())
				{
					Alive = Emitter->GetNumParticles();
					UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA   émetteur état=%d complet=%d"), (int32)Emitter->GetExecutionState(), Instance->IsComplete());
					const FNiagaraDataSet& Data = Emitter->GetParticleData();
					auto Reader = FNiagaraDataSetAccessor<FNiagaraPosition>::CreateReader(Data, FName(TEXT("Position")));
					if (Alive > 0 && Positions)
					{
						FString Names;
						for (const FNiagaraVariable& Var : Data.GetVariables()) Names += FString::Printf(TEXT(" %s(%s)"), *Var.GetName().ToString(), *Var.GetType().GetName());
						UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA   lecteur valide=%d variables :%s"), Reader.IsValid(), *Names);
					}
					for (int32 i = FMath::Max(0, Alive - 8); i < Alive; ++i) { const FNiagaraPosition P = Reader.GetSafe(i, FNiagaraPosition(EForceInit::ForceInit)); Sample += FString::Printf(TEXT(" (%.0f,%.0f,%.0f)"), P.X, P.Y, P.Z); }
				}
			}
		UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA   composant actif=%d enregistré=%d contrôleur=%d jeu=%d"), Component->IsActive(), Component->IsRegistered(), Component->GetSystemInstanceController().IsValid(), World->IsGameWorld());
		UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA image %s : count=%d vivantes=%d positions :%s"), Label, Count, Alive, *Sample);
		return Alive;
	};
	for (int32 i = 0; i < 5; ++i) Frame(TEXT("vide"), 0, nullptr);
	TArray<FVector> Batch;
	for (int32 i = 0; i < 5; ++i) Batch.Add(FVector(100.0 * (i + 1), 10.0 * i, 50.0));
	const int32 AfterBatch = Frame(TEXT("lot 5"), 5, &Batch);
	const int32 AfterEmpty = Frame(TEXT("vide après lot"), 0, nullptr);
	TArray<FVector> Second;
	for (int32 i = 0; i < 3; ++i) Second.Add(FVector(-100.0 * (i + 1), 0.0, 20.0));
	const int32 AfterSecond = Frame(TEXT("lot 3"), 3, &Second);
	UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA premier lot n=5 vivantes=%d ; après vide=%d ; second lot 3 => %d (attendu 5, 5, 8)"), AfterBatch, AfterEmpty, AfterSecond);
	return (AfterBatch == 5 && AfterEmpty == 5 && AfterSecond == 8) ? 0 : 1;
}

int32 URgBuildNiagaraCommandlet::Main(const FString& Params)
{
	// Sans -probe : système de production NS_RgParticles ; avec -probe : sonde du prompt 01 (NS_RgProbe).
	if (!Params.Contains(TEXT("probe"))) return Params.Contains(TEXT("verify")) ? VerifyParticles() : BuildParticles();
	FNiagaraExternalEditContext Context;
	const FString Full = FString(ProbePath) / ProbeName;
	const FString File = FPackageName::LongPackageNameToFilename(Full, FPackageName::GetAssetPackageExtension());
	if (Params.Contains(TEXT("verify"))) return Verify(Full);
	IFileManager::Get().Delete(*File, false, true, true);

	UNiagaraSystem* System = UNiagaraExternalEditUtilities::CreateNiagaraSystem(ProbeName, ProbePath, nullptr, Context);
	Report(Context, TEXT("CreateNiagaraSystem"));
	if (!System) return 1;
	UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA système créé : %s"), *System->GetPathName());

	FNiagaraExternalEditContext Edit(System);
	UNiagaraExternalEditUtilities::AddUserVariable(System, FloatVar(TEXT("User.Probe_Life"), 2.f), Edit);
	Report(Edit, TEXT("AddUserVariable float"));

	{
		// Un tableau est un Data Interface : AddUserVariable refuse la valeur par défaut instanciée ; essai sans valeur.
		FNiagaraExt_UserVariable Array;
		Array.Name = TEXT("User.Probe_Positions");
		Array.Type = FNiagaraTypeDefinition(UNiagaraDataInterfaceArrayPosition::StaticClass());
		UNiagaraExternalEditUtilities::AddUserVariable(System, Array, Edit);
		Report(Edit, TEXT("AddUserVariable tableau Position sans valeur"));
		const FNiagaraVariable Var(Array.Type, TEXT("User.Probe_Positions"));
		if (System->GetExposedParameters().IndexOf(Var) < 0)
		{
			// Repli : l'API externe ignore un Data Interface sans valeur ; ajout direct au magasin de paramètres exposés.
			FNiagaraVariable Direct = Var;
			System->GetExposedParameters().AddParameter(Direct, true);
			UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA tableau ajouté en direct"));
		}
		UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA tableau exposé : %d, DI : %s"), System->GetExposedParameters().IndexOf(Var), System->GetExposedParameters().GetDataInterface(Var) ? TEXT("oui") : TEXT("non"));
	}
	{
		FNiagaraExt_UserVariable Count;
		Count.Name = TEXT("User.Probe_Count");
		Count.Type = FNiagaraTypeDefinition::GetIntDef();
		FNiagaraInt32 Zero;
		Zero.Value = 0;
		Count.DefaultValue.InitializeAs<FNiagaraInt32>(Zero);
		UNiagaraExternalEditUtilities::AddUserVariable(System, Count, Edit);
		Report(Edit, TEXT("AddUserVariable int"));
	}

	UNiagaraEmitter* Template = LoadObject<UNiagaraEmitter>(nullptr, TEXT("/Niagara/DefaultAssets/Templates/Emitters/Minimal.Minimal"));
	UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA modèle émetteur : %s"), Template ? *Template->GetPathName() : TEXT("absent"));
	FNiagaraExt_EmitterTopology Topology;
	UNiagaraExternalEditUtilities::AddEmitter(Template, TEXT("E_Probe"), Topology, Edit);
	Report(Edit, TEXT("AddEmitter"));
	DumpTopology(Topology);

	// Étape 3 : apparition par lot. SpawnPerFrame lit User.Probe_Count ; la position vient d'un élément du tableau.
	UNiagaraScript* SpawnPerFrame = LoadObject<UNiagaraScript>(nullptr, TEXT("/Niagara/Modules/Emitter/SpawnPerFrame.SpawnPerFrame"));
	FNiagaraExt_StackItemReference Update(System, TEXT("E_Probe"), TEXT("EmitterUpdateScript"));
	FNiagaraExt_ModuleTopology SpawnModule;
	UNiagaraExternalEditUtilities::AddModule(Update, SpawnPerFrame, SpawnModule, Edit);
	Report(Edit, TEXT("AddModule SpawnPerFrame"));
	UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA module ajouté : %s"), *SpawnModule.ModuleName.ToString());
	for (const FNiagaraExt_StackInputTopology& Input : SpawnModule.Inputs) UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA   entrée %s (%s)"), *Input.Name.ToString(), *Input.Type.GetName());
	{
		FNiagaraExt_StackItemReference Ref = Update;
		Ref.ModuleName = SpawnModule.ModuleName;
		Ref.InputNameStack.Add(TEXT("Spawn Count"));
		FNiagaraExt_StackInputValue Value;
		FNiagaraExt_StackInputData_Linked Linked;
		Linked.LinkedVariable.Name = TEXT("User.Probe_Count");
		Linked.LinkedVariable.Type = FNiagaraTypeDefinition::GetIntDef();
		Value.InitializeAs<FNiagaraExt_StackInputData_Linked>(Linked);
		UNiagaraExternalEditUtilities::SetStackInputData(Ref, Value, Edit);
		Report(Edit, TEXT("SetStackInputData SpawnCount lié"));
	}
	{
		FNiagaraExt_StackItemReference Init(System, TEXT("E_Probe"), TEXT("ParticleSpawnScript"), TEXT("InitializeParticle"));
		FNiagaraExt_ModuleTopology Module;
		UNiagaraExternalEditUtilities::GetModuleTopology(Init, Module, Edit);
		FString Names;
		for (const FNiagaraExt_StackInputTopology& Input : Module.Inputs) Names += FString::Printf(TEXT(" %s(%s)"), *Input.Name.ToString(), *Input.Type.GetName());
		UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA InitializeParticle :%s"), *Names);
	}
	UNiagaraScript* SelectPosition = LoadObject<UNiagaraScript>(nullptr, TEXT("/Niagara/DynamicInputs/Arrays/SelectPositionFromArray.SelectPositionFromArray"));
	UNiagaraScript* ExecIndex = LoadObject<UNiagaraScript>(nullptr, TEXT("/Niagara/DynamicInputs/Execution/ReturnExecIndex.ReturnExecIndex"));
	UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA scripts : SelectPositionFromArray=%d ReturnExecIndex=%d"), SelectPosition != nullptr, ExecIndex != nullptr);
	{
		// Module SetParameters : Particles.Position = SelectPositionFromArray (mode Direct Set, indice = ExecIndex, tableau lié).
		FNiagaraExt_StackItemReference Spawn(System, TEXT("E_Probe"), TEXT("ParticleSpawnScript"));
		FNiagaraExt_SetParameterEntry Entry;
		Entry.Variable.Name = TEXT("Particles.Position");
		Entry.Variable.Type = FNiagaraTypeDefinition::GetPositionDef();
		FNiagaraPosition Zero(EForceInit::ForceInit);
		Entry.DefaultValue.InitializeAs<FNiagaraPosition>(Zero);
		FNiagaraExt_ModuleTopology SetModule;
		UNiagaraExternalEditUtilities::AddSetParametersModule(Spawn, { Entry }, SetModule, Edit);
		Report(Edit, TEXT("AddSetParametersModule"));
		UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA module SetParameters : %s"), *SetModule.ModuleName.ToString());
		for (const FNiagaraExt_StackInputTopology& Input : SetModule.Inputs) UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA   entrée %s (%s)"), *Input.Name.ToString(), *Input.Type.GetName());

		FNiagaraExt_StackItemReference Ref = Spawn;
		Ref.ModuleName = SetModule.ModuleName;
		Ref.InputNameStack.Add(TEXT("Particles.Position"));
		FNiagaraExt_StackInputValue Value;
		FNiagaraExt_StackInputData_DynamicInput Dyn;
		Dyn.DynamicInputAsset = SelectPosition;
		Value.InitializeAs<FNiagaraExt_StackInputData_DynamicInput>(Dyn);
		UNiagaraExternalEditUtilities::SetStackInputData(Ref, Value, Edit);
		Report(Edit, TEXT("SetStackInputData Position dynamique"));
		FNiagaraExt_DynamicInputChainRef Chain;
		UNiagaraExternalEditUtilities::GetDynamicInputChain(Ref, Chain, Edit);
		Report(Edit, TEXT("GetDynamicInputChain"));
		const UEnum* SamplingEnum = nullptr;
		for (const FNiagaraExt_DynamicInputChainRef& Child : Chain.Get().Inputs)
			if (Child.Get().Name == TEXT("Array Sampling Mode")) SamplingEnum = Child.Get().Type.GetEnum();
		auto Nested = [&Ref](const TCHAR* Name)
		{
			FNiagaraExt_StackItemReference Nested = Ref;
			Nested.InputNameStack.Add(Name);
			return Nested;
		};
		if (SamplingEnum)
		{
			for (int32 i = 0; i + 1 < SamplingEnum->NumEnums(); ++i)
				UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA   Array Sampling Mode %d = %s"), i, *SamplingEnum->GetDisplayNameTextByIndex(i).ToString());
			FNiagaraExt_StackInputValue Mode;
			FNiagaraExt_StackInputData_Enum EnumData;
			EnumData.Enum = const_cast<UEnum*>(SamplingEnum);
			EnumData.EnumName = *SamplingEnum->GetNameStringByIndex(1);
			Mode.InitializeAs<FNiagaraExt_StackInputData_Enum>(EnumData);
			UNiagaraExternalEditUtilities::SetStackInputData(Nested(TEXT("Array Sampling Mode")), Mode, Edit);
			Report(Edit, TEXT("SetStackInputData Array Sampling Mode"));
		}
		{
			FNiagaraExt_StackInputValue Array;
			FNiagaraExt_StackInputData_Linked Linked;
			Linked.LinkedVariable.Name = TEXT("User.Probe_Positions");
			Linked.LinkedVariable.Type = FNiagaraTypeDefinition(UNiagaraDataInterfaceArrayPosition::StaticClass());
			Array.InitializeAs<FNiagaraExt_StackInputData_Linked>(Linked);
			UNiagaraExternalEditUtilities::SetStackInputData(Nested(TEXT("Position Array")), Array, Edit);
			Report(Edit, TEXT("SetStackInputData Position Array lié"));
		}
		{
			FNiagaraExt_StackInputValue Index;
			FNiagaraExt_StackInputData_DynamicInput IndexDyn;
			IndexDyn.DynamicInputAsset = ExecIndex;
			Index.InitializeAs<FNiagaraExt_StackInputData_DynamicInput>(IndexDyn);
			// Après un interrupteur statique, le contexte garde l'ancienne pile : un nouveau contexte la reconstruit.
			FNiagaraExternalEditContext Refreshed(System);
			UNiagaraExternalEditUtilities::SetStackInputData(Nested(TEXT("Direct Array Index")), Index, Refreshed);
			Report(Refreshed, TEXT("SetStackInputData Direct Array Index = ExecIndex (nouveau contexte)"));
		}
	}
	FNiagaraExt_SystemSummary Summary;
	UNiagaraExternalEditUtilities::GetSystemSummary(System, Summary, Edit);

	{
		// Matériau du renderer sprite par les données JSON du renderer (indice 0).
		FNiagaraExt_StackItemReference Renderer(System, TEXT("E_Probe"));
		Renderer.RendererIndex = 0;
		FNiagaraExt_RendererData Data;
		UNiagaraExternalEditUtilities::GetRendererData(Renderer, Data, Edit);
		Report(Edit, TEXT("GetRendererData"));
		UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA renderer avant : %s"), *Data.PropertyValues.Replace(TEXT("\n"), TEXT(" ")).Replace(TEXT("\r"), TEXT("")).Replace(TEXT("\t"), TEXT("")).Left(900));
		Data.PropertyValues = TEXT("{\"Material\":\"/Niagara/DefaultAssets/DefaultSpriteMaterial.DefaultSpriteMaterial\"}");
		UNiagaraExternalEditUtilities::SetRendererData(Renderer, Data, Edit);
		Report(Edit, TEXT("SetRendererData matériau"));
		UNiagaraExternalEditUtilities::GetRendererData(Renderer, Data, Edit);
		UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA renderer après : %s"), *Data.PropertyValues.Replace(TEXT("\n"), TEXT(" ")).Replace(TEXT("\r"), TEXT("")).Replace(TEXT("\t"), TEXT("")).Left(900));
	}
	System->RequestCompile(false);
	System->WaitForCompilationComplete(true, true);
	FNiagaraExt_SystemCompileState Compile;
	UNiagaraExternalEditUtilities::GetSystemCompileState(System, Compile, Edit);
	Dump(TEXT("compilation"), Compile);
	UE_LOG(LogRgNiagara, Display, TEXT("RG_NIAGARA sauvegarde : %d"), Save(System) ? 1 : 0);
	return 0;
}
