# Prompt 08 — Interfaces, lot D : rejeu, dossier utilisateur, présentation

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-interfaces.md](contrat-interfaces.md), [contrat-inventaire.md](contrat-inventaire.md).

- Objectif : ajouter `IHostReplays` (`TryPrepare` de `HostReplays`, empreintes, verdict), `IHostUserData` (chemins de `HostPaths`, verrou et migration de `HostUserData` et `UserDataMigration`) et `IPresentationServices` avec une interface par objet créé (`IKeychainDynamics`, `IDriverBodyDynamics`, `IWindowNetDynamics`, `IWindscreenDrops`, `IWindscreenGlass`, `IWindscreenWater`, `IDashboardLights`, `IDashboardRehearsal`, `IWiperRehearsal`, plus `ICameraAnchorRules`, `ISceneRules`, `IWakeSelector` d'après l'inventaire). Compléter `IHostServices` : `Replays`, `UserData`, `Presentation`.
- Chaque interface reprend les membres que le code Godot appelle (inventaire, colonne « Interface cible »). Les objets à état (dynamiques, gouttes) sont créés une fois par véhicule ; leurs méthodes de pas reçoivent `in`/`ref` et des `Span`, aucun appel par goutte ou par point ; un tableau de gouttes se lit par `ReadOnlySpan`. Si l'inventaire a classé une classe en `D` (donnée publiée par la vue), ne rien créer ici.
- Les classes de l'hôte deviennent `sealed` et implémentent l'interface ; un constructeur public utilisé par un client passe à la fabrique de `IPresentationServices`. Calculs inchangés : aucune formule, ordre de flottants ni valeur modifiés (équivalences vertes).
- Fichiers de départ : `src/RacingGame.Host/HostReplay.cs`, `Session/HostUserData.cs`, `Session/HostPaths.cs`, `Presentation/*Dynamics*.cs`, `Presentation/Windscreen*.cs`, `Presentation/Dashboard*.cs`, `CameraAnchorRules.cs`, `SceneRules.cs`, `WakeSelector.cs`, `HostServices` du prompt 07.
- Scénarios d'itération : `RG_ONLY=contrat d'hôte : interfaces|équivalence|rejeu|pare-brise|tableau de bord|architecture`. Aucun scénario ni seuil modifié.
- Fin du lot : banc de l'hôte, un contrôle à la fois, rien d'autre sur la machine (`exclusif machine`) ; un `AVERT` se signale ; `FAIL` : corriger.
- Critère de sortie : « interfaces » PASS (toutes les interfaces ont une seule implémentation dans l'hôte) ; équivalences et rejeu verts ; durée du banc et `AVERT` au compte rendu ; commit.
