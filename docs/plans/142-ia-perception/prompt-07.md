# Prompt 07 — Un humain à 100 ms de latence

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-scenarios.md](contrat-scenarios.md) (§ 1 et C3), [contrat-vue.md](contrat-vue.md) (§ 4 et 6).

- **Objectif.**
  - Étendre `NetworkRigSetup` d'un paramètre optionnel de fabrique de pilotes d'IA (`Func<int, IDriverCommandSource>? AiDriver = null`) : sans lui, le banc est inchangé ; avec lui, `NetworkRig` compose les IA de cette fabrique.
  - Écrire C3 (`HumainCentMs`) dans `IaCourseTests` et son harnais (`IaCourseScenarios`).
  - **D'abord mesurer** la référence de C3 sans perception (`avoidance: false`), sans puis avec 100 ms : contacts de l'humain avec une IA, dans les deux cas. Les écrire dans `docs/mesures/ia-perception-reference.md` (section C3).
  - Puis avec perception : atteindre le seuil de C3.
- **Fichiers de départ.**
  - `src/RacingGame.Harness/NetworkRig.cs` (`NetworkRigSetup`, constructeur : `NewDriver`, `ComposeAi`, `HumanDriver`, `HumanPace`), `DeuxClientsScenarios.cs` (exemple d'usage).
  - `src/RacingGame.Race.Server/RaceServer.cs` (`OnCarState`, `_state`), `RaceViewBuilder.cs` (`AddHuman`).
  - Le compteur de contacts de l'humain : rechercher `ContactLedger` et `CarContactCount` dans `NetworkRig.cs` et `ContactReseauScenarios.cs`.
- **Règles.**
  - Si, sans latence, l'humain subit un contact avec perception : `Bloqué (échec : …)` avec les chiffres, sans élargir le seuil.
  - Si le contact à 100 ms vient d'une extrapolation fausse (position prédite loin de la position réelle de l'humain), le diagnostiquer par `SigmaOf`, `AgeSeconds` et la vitesse de lacet avant de toucher aux constantes.
  - Les tests de `RaceViewBuilderTests` et leurs valeurs restent intouchables.
- **Scénarios d'itération.** `./tools/test.ps1 -Palier reference -Only HumainCentMs` ; `-Palier unit -Only RaceView` ; `-Palier unit,architecture`.
- **Critère de sortie.** C3 passe. Les Acquis proposés donnent les contacts de référence sans perception (0 ms et 100 ms), ceux avec perception et le nom du paramètre ajouté à `NetworkRigSetup`.
