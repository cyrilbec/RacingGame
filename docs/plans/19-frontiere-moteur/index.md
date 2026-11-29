# Chantier « frontière moteur » — index

Orchestrateur : Haiku, thinking low

Objectif : client Godot mince. La logique pure passe dans `RacingGame.Frontend` ; la composition et le cycle de vie passent dans la façade `RacingGame.Host` (`GameHost`, `FrameView` en structures simples, repères Godot/Unreal/Unity) ; cœur compatible AOT. Prépare un portage Unreal ou Unity sans l'écrire.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 19-frontiere-moteur

## Règles communes

- Démarrer après le merge du plan 14 (dégâts) dans `main`, puis `git rebase main` sur `feature/frontiere-moteur`.
- Solveur `RacingGame.Physics` intouché, hors `.csproj` et JSON du prompt 03 ; `fingerprints/solver.json` jamais régénéré.
- Déplacement = transcription fidèle (mêmes formules, même ordre) ; un écart voulu se signale, il ne se décide pas dans le prompt.
- Scénarios du plan préfixés « frontend : », « host : » ou « json : ».
- Validation : règle de `AGENTS.md` (`RG_ONLY` puis headless complet à chaque prompt, Godot au dernier).

## Contrats figés

- [contrat-projets.md](contrat-projets.md) : projets, références, propriétés AOT, contextes JSON.
- [contrat-repere.md](contrat-repere.md) : `EngineCoordinates`, formules et cas de référence.
- [contrat-contenu.md](contrat-contenu.md) : `IContentStore`, catalogues, réglages JSON et migration.
- [contrat-frameview.md](contrat-frameview.md) : disposition de `FrameView`, `HostBuffers`.
- [contrat-gamehost.md](contrat-gamehost.md) : `HostOptions`, `GameHost`, inventaire (prompt 01).

## Acquis

- Prompt 16 : READMEs Frontend et Host écrits, non relus contre le code ; validation et archivage non faits (consigne utilisateur) ; essais en jeu à faire.
- Prompt 15 : revue du diff ; migration .cfg faite avant toute lecture, inverse de rotation dans EngineCoordinates (ToIsoRotation), ReplayDirector après loop.Start ; fingerprints inchangé ; aucun build ni scénario lancé.
- Prompt 14 : guide docs/portage-moteur.md (contrat des 6 shaders et des shaders en ligne, dégâts visuels, cibles Unreal/Unity) ; check_plans et scénarios non lancés.
- Prompt 13 : règles d'architecture de la frontière (composition client, ConfigFile, AOT) ; scénario architecture vert ; docs ARCHITECTURE.md à jour.
- Prompt 12 : édition des commandes par GameHost.SendAction ; HWND lu une fois ; ControlsHost garde le service partagé (raccord conservé pour l'écran des commandes et le panneau FFB) ; build client passé, scénarios non lancés.
- Prompt 11 : RacingGameRoot passe par GameHost et applique FrameView aux nœuds ; PhysicsRunner et ControlsHost.Driving supprimés ; ControlsHost réduit à un relais temporaire ; build client passé, scénarios non lancés.
- Prompt 10 : GameHost (Create/Compose/Start/Tick/Dispose), HostOptions, HostAction, ControlsService et ReplayDirector dans RacingGame.Host ; StudioBankSource passé dans RacingGame.Audio ; scénario « host : gamehost » ajouté ; builds Host et Headless passés, scénario non lancé.
- Prompt 06 : réglages JSON (Frontend.Settings) et LegacySettingsImporter ; ConfigFile limité à l'importeur ; scénario « frontend : réglages » écrit, non lancé.
- Prompt 05 : IContentStore et catalogues (RacingGame.Frontend.Content) ; GodotContentStore côté client ; scénario « frontend : catalogues » passe ; build client non vérifié.
- Prompt 03 : JSON par contextes générés (Physics, Session, Controls), membres par défaut en set, structs de direction non readonly ; scénario « json : configuration » passe avec empreintes inchangées ; build sans avertissement AOT vérifié sur ce scénario seul.
- Prompt 09 : FrameView, HostBuffers et FrameViewBuilder (RacingGame.Host) avec scénario « host : frameview » ; 6 champs à 0 faute de source ; build et scénario non vérifiés.
- Prompt 08 : WeatherLookModel et RubberOverlayGeometry (RacingGame.Frontend) portent les formules ; WeatherLook et RubberOverlay réduits à l'application Godot ; géométrie de gomme dédoublonnée avec indices ; build et scénario non vérifiés.
- Prompt 07 : CameraRig (RacingGame.Frontend/Camera) porte cycle des vues, poursuite, regard, rétroviseurs, FOV et caméra libre ; ChaseCamera réduit à lecture, conversion et écriture ; scénario « frontend : caméra » ajouté ; build et scénario non vérifiés.
- Prompt 04 : préréglages de repère moteur (EngineCoordinates dans RacingGame.Frontend, CoordinateConverter délégué) ; build et scénario non vérifiés.
- Prompt 02 : projets RacingGame.Frontend et RacingGame.Host créés (références, IsAotCompatible sur les csproj, graphe ArchitectureScenarios à jour) ; build non vérifié.
- Prompt 01 : inventaire de la composition rempli dans contrat-gamehost.md (3 écarts signalés : service Controls partagé, Compose/WiperSpecsProvider séparés de Start, AudioBackendContextFactory ; HostAction 0-13, séquences _Ready et _ExitTree numérotées).

## Prompts

- [Prompt 01 — Inventaire de la composition du client](prompt-01.md) — Fait
- [Prompt 02 — Projets Frontend et Host, analyseurs AOT](prompt-02.md) — Fait
- [Prompt 03 — JSON par génération de code, AOT sans avertissement](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Préréglages de repère moteur](prompt-04.md) — Fait — dépend de 02
- [Prompt 05 — Contenu et catalogues sans Godot](prompt-05.md) — Fait — dépend de 03
- [Prompt 06 — Réglages en JSON et migration des .cfg](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — CameraRig sans moteur](prompt-07.md) — Fait — dépend de 04 — essai en jeu
- [Prompt 08 — Météo et gomme : calculs sans moteur](prompt-08.md) — Fait — dépend de 04
- [Prompt 09 — FrameView et son remplissage](prompt-09.md) — Fait — dépend de 07
- [Prompt 10 — GameHost : composition et cycle de vie](prompt-10.md) — Fait — dépend de 01, 06, 08, 09
- [Prompt 11 — Client Godot sur GameHost : composition et image](prompt-11.md) — Fait — dépend de 10 — essai en jeu
- [Prompt 12 — Commandes : fenêtre et actions par l'hôte](prompt-12.md) — Fait — dépend de 11 — essai en jeu
- [Prompt 13 — Règles d'architecture de la frontière](prompt-13.md) — Fait — dépend de 12
- [Prompt 14 — Guide de portage et contrat des shaders](prompt-14.md) — Fait — dépend de 13
- [Prompt 15 — Revue du diff](prompt-15.md) — Fait — dépend de 14
- [Prompt 16 — Finalisation](prompt-16.md) — À faire — dépend de 15 — essai en jeu
