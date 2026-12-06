# Prompt 05 — Interfaces, lot A : session, image, événements

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-interfaces.md](contrat-interfaces.md), [contrat-inventaire.md](contrat-inventaire.md).

- Objectif : ajouter au contrat `IGameSession`, `IHostBuffers`, `IHostEvents` (et l'interface de la fenêtre du pare-brise si l'inventaire l'exige) et les faire implémenter par `GameHost`, `HostBuffers`, `HostEvents` (classes `sealed`, comportement inchangé). Signatures : `contrat-interfaces.md`, corrigé par l'inventaire.
- `Tick(double, ref FrameView)` garde sa signature et son corps ; les propriétés de lecture renvoient des `ReadOnlySpan<T>` sur les tampons existants, sans copie. `HostBuffers.DescribeFfbStatus` (qui cite Controls et ForceFeedback) sort de la surface : la chaîne est déjà publiée par `FfbStatus` ; la méthode devient interne à l'hôte, ses appelants clients migrent au prompt 10 par `IHostBuffers.FfbStatus`.
- Aucun client n'est rebranché ici : Godot et l'adaptateur continuent d'appeler les classes (elles implémentent les interfaces). `GameHost.Create(HostOptions)` reste.
- Les membres publics de `GameHost` qui ne sont pas dans une interface restent tant que le client Godot les appelle (inventaire) ; leur sort est réglé aux prompts 06 à 08.
- Fichiers de départ : `src/RacingGame.Host/GameHost.cs` (~21, 187-377), `GameHost.Tick.cs` (~70), `HostBuffers.cs`, `HostEvents.cs` (~82), `HostRates.cs`.
- Scénarios d'itération : `RG_ONLY=contrat d'hôte : interfaces|frontière : surface|frontière : client factice|pause|natif :|architecture`. Ne modifier aucun scénario ni seuil.
- Critère de sortie : les trois interfaces sont implémentées une seule fois (« interfaces » ne signale plus que les lots 06 à 08) ; 0 octet par `Tick` inchangé (« client factice ») ; empreintes inchangées ; commit.
