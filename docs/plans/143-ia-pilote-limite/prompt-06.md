# Prompt 06 — Dans le jeu : trois crans, niveau et style

Modèle : Sonnet, thinking high (pilote historique identique au bit, 0 allocation dans le pas)

Contrats à lire : [contrat-parts.md](contrat-parts.md) (§ 2, 5, 6 et 8), [contrat-fichiers.md](contrat-fichiers.md) (§ 1 à 5), [contrat-scenarios.md](contrat-scenarios.md) (conditions communes, L1 à L7b).

- Objectif et périmètre : `AiLineSource` résout aussi le bloc `limit` et l'enveloppe ; `AiRoster` fabrique le pilote à la limite ; le niveau et `DriverStyle` agissent sur ρ.
- Fichiers de départ : `src/RacingGame.Race.Server/AiLineSource.cs` (`AiLineSource.Resolve`), `src/RacingGame.Race.Server/AiRoster.cs` (`AiRoster.Factory`), `src/RacingGame.Race.Server/LimitEnvelopeSource.cs` (`LimitEnvelopeSource.Resolve`), `src/RacingGame.AI/AiDriver.Limit.cs`, `src/RacingGame.AI/AiDriver.cs` (`Style`, `LapFactor`), `src/RacingGame.AI/DriverStyle.cs`, `src/RacingGame.AI/Limit/CornerConfidence.cs` (`CornerConfidence.Corner`), `src/RacingGame.Host/GameHost.Compose.cs`, `src/RacingGame.Race.Dedicated/DedicatedServer.cs`, `tests/RacingGame.Race.Tests/AiLineSourceTests.cs`.
- Résolution, à la composition :
  1. spéciale ouverte ou `LimitVerdict` posé, avec révisions et empreintes courantes : pilote historique, sans avertissement ;
  2. bloc `Usable` : cran 1 ou 2 selon `Kind` ;
  3. sinon, avertissement (statut, révision en cause, commande `--ai-limit --stage … --vehicle …`), puis cran 2 calculé : enveloppe, couloir de l'étape 1 du générateur à 0,05 m de vibreur, `LimitLineOptimizer`, `LimitLevel.CommonUse`, écrit dans le cache avec ses révisions ;
  4. enveloppe ou ligne impossible : avertissement et pilote historique.
- Un `LimitCourse` par couple et par configuration, partagé ; un `LimitControl` par voiture. `BindsWetGrip` et la capacité du § 8 sont posés dans `AiRoster` pour les deux pilotes. L'eau n'agit pas encore sur le pilote à la limite : jusqu'au prompt 07, spéciale avec de l'eau = pilote historique.
- Avec `Limit`, le style ne refait aucun profil dans le pas : ni `SpeedProfile`, ni `LimitProfile`.
- Si L2 sort de ±0,005 : mesurer le temps à ρ = 0,9, 0,8 et 0,7 sur les deux couples, puis corriger par un gain commun sur l'écart demandé, justifié par ces mesures. Jamais en changeant le seuil.
- Texte d'aide de `session.aiLevel` (`src/RacingGame.Launcher/OptionHelp.cs`) : 100 = la limite de la voiture sur ce circuit.
- Scénarios d'itération, un à la fois : `./tools/test.ps1 -Palier unit -Only AiLineSource` ; `-Palier unit -Only AiRoster` ; `-Palier unit -Only IaGrille` ; `-Palier reference -Only IaLimite` ; `-Palier reference -Only IaRythme` ; `-Palier reference -Only Determinisme` ; `-Palier unit -Only HebergerRejoindre` ; `-Palier unit -Only EnvoiReplay` ; `-Palier architecture`.
- Critère de sortie : L1 à L7b passent. Le compte rendu donne T50, T80, T100 des deux couples, la durée de composition au cran 1 et celle du cran 2 sans cache.
