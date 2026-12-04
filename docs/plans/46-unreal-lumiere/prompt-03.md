# Prompt 03 — Réglages du projet et état du rendu

Modèle : Sonnet, thinking low (C++ Unreal court, première compilation des shaders à surveiller).

Contrats à lire : [contrat-outils.md](contrat-outils.md), [contrat-projet.md](contrat-projet.md).

- Objectif : activer DirectX 12, le ray tracing, Lumen, les Virtual Shadow Maps, Nanite et TSR dans le projet, et journaliser l'état effectif du rendu.
- Comportement existant touché : premier lancement long (compilation des shaders) ; l'image reste noire jusqu'au prompt 04.
- Fichiers de départ :
  - `src/clients/RacingGame.Client.Unreal/Config/DefaultEngine.ini` (sections à ajouter, sans toucher aux sections présentes).
  - Nouveaux `RacingRender.h` et `.cpp` dans `src/clients/RacingGame.Client.Unreal/Source/RacingGame/`.
  - `RacingGameMode.cpp`, `ARacingGameMode::StartPlay` (l.~73-104) : appel de `RacingRender::LogState()`.
  - `RacingGame.Build.cs` : ajouter `RenderCore` et `RHI` aux dépendances si l'édition des liens les demande.
- Vérification : `./tools/unreal/build.ps1`, `./tools/unreal/test.ps1`, puis un lancement de 60 s en fenêtre : `UnrealEditor.exe <uproject> -game -windowed -ResX=1280 -ResY=720 -unattended -nosplash -nosound -log -abslog=<fichier>`, arrêté ensuite. Le chemin du moteur vient de `tools/unreal/find-unreal.ps1`. Lire la ligne `RG_RENDER etat` dans le journal.
- Scénarios d'itération : aucun.
- Critère de sortie : la ligne `RG_RENDER etat` porte les valeurs attendues du contrat ; aucune ligne `RG_RENDER cvar absente`.
- Une valeur différente de l'attendu (carte graphique ou pilote qui refuse le ray tracing, nom de variable inconnu) : ne pas la masquer, rendre `Bloqué (échec : <ligne relevée>)`.
- Acquis à proposer : ligne `RG_RENDER etat` complète, durée de la première compilation des shaders.
