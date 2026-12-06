# Prompt 01 — Inventaire mesuré et découpage du contrat

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-inventaire.md](contrat-inventaire.md), [contrat-interfaces.md](contrat-interfaces.md).

- Préalable : `git rebase <branche de campagne>` ; les plans 71, 73, 74, 75 et 76 doivent y être intégrés, sinon `Bloqué (dépendance : plans …)`. Noter `RG_API_VERSION` et `FrameView.CurrentVersion` lus sur la branche.
- Objectif : remplacer les sections de `contrat-inventaire.md` par la mesure exhaustive. Script jetable dans le dossier de l'agent (rien de commité) : types publics de `src/RacingGame.Host` (classe, struct, enum, interface, délégué) ; pour chacun, fichiers de `src/clients/RacingGame.Client.Godot` (hors `vehicles/`) et de `src/RacingGame.Host.Native` qui le citent ; membres de `GameHost`, de `HostSettings` (statiques compris) et des statiques de `Host` appelés (fichier:ligne, fréquence image, chargement ou une fois). Le launcher : comptage seulement.
- Classer chaque type (famille, devenir `D`, `I`, `S`, `H`, prompt) et chaque membre (interface cible). Un type de logique appelé par Godot (dynamiques de présentation, `SceneRules`, `WakeSelector`, `HostReplays`, `HostSettings` statique, `DirectoryHostContent`, `UserDataMigration`, `HostUserData`, `HostPaths`) : `S` ou `I`, ou `D` si l'hôte peut publier la donnée dans la vue ; jamais dans le contrat tel quel.
- Fuites : réflexion sur les types en `D` et `I` (champs, propriétés, signatures, récursivement) : tout type de Physics, Session, Frontend, Controls, ForceFeedback, Audio, AI atteint, avec le remède. Mesurer d'abord `HostBuffers.DescribeFfbStatus`, `FrameView.cs` (`using RacingGame.Physics.Contracts`) et `HostOptions`.
- Lister les conversions de représentation sans règle tolérées (`Utf8Text64.From`, `Text`, ...), les appels par élément à regrouper, les types qui changeraient une disposition (question ouverte Q3). Corriger `contrat-interfaces.md` si l'inventaire le contredit (ajout ou déplacement de membre, pas de renommage inutile).
- Fichiers de départ : `src/RacingGame.Host/GameHost*.cs`, `HostSettings*.cs`, `HostBuffers.cs`, `HostCommands.cs`, `HostOptions.cs`, `src/clients/RacingGame.Client.Godot/RacingGameRoot*.cs`, `src/RacingGame.Host.Native/NativeHost.cs`, `Exports*.cs`.
- Compte rendu : nombre de types par devenir, de membres par fréquence, de fuites ; les cinq risques les plus lourds ; Q1 à Q3 à confirmer.
- Critère de sortie : aucun type public de l'hôte non classé ; `python -I tools/check_plans.py` sans erreur ; commit de `contrat-inventaire.md` et `contrat-interfaces.md`, sans l'index.
