# Prompt 01 — Sonde : Niagara est-il productible par script ?

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-niagara.md](contrat-niagara.md).

- Objectif : trancher par l'expérience comment produire et alimenter `NS_RgParticles`, puis remplir la section « Verdict » du contrat. Aucun changement de rendu du jeu.
- Activer Niagara pour de bon : plugin `Niagara` dans `src/clients/RacingGame.Client.Unreal/RacingGame.uproject`, module `Niagara` dans `Source/RacingGame/RacingGame.Build.cs` (l.9) ; `tools/unreal/build.ps1` doit passer.
- Sonde, dans l'ordre, chaque étape prouvée par un journal (`UnrealEditor-Cmd -run=pythonscript`, comme `build-materials.ps1`) :
  1. Python : script jetable `tools/unreal/rg_niagara_probe.py` qui crée `/Game/Generated/Niagara/NS_RgProbe` (fabrique `NiagaraSystemFactoryNew` ou duplication d'un modèle du moteur `/Niagara/DefaultAssets/Templates/…`), y ajoute un émetteur à renderer sprite, expose un paramètre utilisateur float et un tableau de vecteurs, pose le matériau, sauvegarde, recharge et liste les paramètres exposés. Noter chaque appel refusé (API absente de `unreal.*`).
  2. Si Python échoue sur l'ajout de modules ou de paramètres : chercher dans les en-têtes du moteur (`Engine/Plugins/FX/Niagara/Source/NiagaraEditor/Public` et `Internal`, chemin du moteur par `tools/unreal/find-unreal.ps1`) les fonctions exportées `NIAGARAEDITOR_API` d'ajout de module à une pile, d'ajout d'émetteur à un système et de réglage d'entrée de module ; si elles existent, prototype minimal : module `RacingGameEditor` + commandlet qui fait l'étape 1, compilé par `build.ps1` et lancé par `UnrealEditor-Cmd -run=<nom>`.
  3. Voie d'alimentation : avec le système sondé, vérifier par le C++ (test d'automatisation jetable ou journal au `BeginPlay`) qu'un lot de N particules apparaît à une image donnée, d'abord par Niagara Data Channel, sinon par tableaux utilisateur + compte.
- Verdict : remplir « Verdict » dans `contrat-niagara.md` (voie, production, preuves, écarts). Supprimer les ressources et le code jetables qui ne serviront pas au prompt 06 ; garder ce qui servira (nommé comme dans le contrat).
- Ne pas toucher au jeu : `RacingTireEmissions`, `RacingSpray`, `RacingParticlePool` restent tels quels.
- Scénarios d'itération : aucun headless (aucun code d'hôte) ; `tools/unreal/build.ps1` et `tools/unreal/test.ps1` en fin de prompt. Ne pas lancer la suite headless pendant un import Unreal.
- Critère de sortie : section « Verdict » remplie avec preuves ; Niagara activé, build et tests Unreal verts. Unreal introuvable : `Bloqué (échec : Unreal absent)`.
