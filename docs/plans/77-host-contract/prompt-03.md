# Prompt 03 — Contrat : projet, vues, événements, session

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-inventaire.md](contrat-inventaire.md).

- Objectif : créer `src/RacingGame.Host.Contract/RacingGame.Host.Contract.csproj` (règles de `contrat-regles.md`, `AllowUnsafeBlocks` seulement si un type déplacé l'exige), l'ajouter à `RacingGame.sln`, le référencer depuis `RacingGame.Host.csproj`, et déplacer par `git mv` les types `D` des familles `vue`, `session` et événements : `FrameView*.cs` (sous-vues comprises), `SessionInfo` et sous-types, `HostEvent`, `HostEventKind`, `Utf8Text64/128`, `SkidPointView`, `HostFfbPoint`, énumérations associées. Liste exacte : colonne `Devenir` = `D` et prompt = 03 de `contrat-inventaire.md`.
- Une classe avec état ou logique (par exemple `HostBuffers`, `HostEvents`, `FrameViewBuilder`) reste dans l'hôte jusqu'au prompt 05. Un fichier mixte se coupe : données dans le contrat, logique dans l'hôte, sans renommer. Un membre `internal` d'un type déplacé utilisé par l'hôte devient `public` si c'est une donnée, sinon une méthode d'extension de l'hôte.
- Fuites listées dans `contrat-inventaire.md` pour ces types : appliquer le remède prévu ; sans remède admis, `Bloqué (décision : <type>)`.
- Ne rien changer au comportement : mêmes champs, tailles et décalages ; `FrameView.CurrentVersion`, `RG_API_VERSION`, `rg_frame_view.h`, empreintes inchangés. Un écart de disposition : `Bloqué (décision : disposition <type>)`, aucune version réservée.
- Ne pas modifier de scénario existant ni de seuil.
- Fichiers de départ : `src/RacingGame.Host/FrameView*.cs`, `SessionInfo.cs`, `HostEvents.cs`, `HostBuffers.cs` (`SkidPointView`), `HostRates.cs`, `RacingGame.sln`.
- Scénarios d'itération : `RG_ONLY=frameview|natif :|champs consommés|équivalence|contrat d'hôte : assemblage|architecture`. Build (csproj) : Host, Host.Native, Headless, client Godot.
- Critère de sortie : « assemblage » ne liste plus que les types des prompts 04 à 08 ou passe ; tous les autres PASS ; types déplacés (nombre) et fuites remédiées au compte rendu ; commit.
