# Prompt 02 — Enveloppes livrées, mesurées ou mises en cache

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-fichiers.md](contrat-fichiers.md) (§ 2 à 4).

- Objectif et périmètre : `LimitEnvelopeRecord` et son fichier ; `LimitEnvelopeSource` (contenu, puis cache, puis mesure et écriture du cache) dans `src/RacingGame.Race.Server/` ; outil `--ai-envelopes` ; enveloppes des 9 couples voiture et gomme écrites dans `content/vehicles/<véhicule>/ai/`.
- La sonde passe de `RacingGame.Harness` à `RacingGame.Race.Server`, comme `DriverCapabilityProbe` : le serveur ne peut pas référencer le harnais (`RG0001`). Sa piste plate devient un type privé. Le calcul ne change pas : mêmes tables au bit près avant et après le déplacement.
- `LimitEnvelopeSource.Resolve(string vehicleId, in VehicleSpecs specs, VehicleConfiguration configuration, out LineOrigin origin)` suit `AiLineSource` : verrou, résultat gardé en mémoire, écriture temporaire puis renommage, avertissement par la fonction reçue, aucune exception d'entrée-sortie. Une mesure impossible rend nul.
- Fichiers de départ : `src/RacingGame.Harness/LimitEnvelopeProbe.cs` (`LimitEnvelopeProbe.Measure`), `src/RacingGame.Harness/FlatTrack.cs` (`FlatTrack`), `src/RacingGame.Race.Server/AiLineSource.cs` (`AiLineSource.Resolve`), `src/RacingGame.AI/Limit/LimitEnvelope.cs` (`LimitEnvelopeData`), `src/RacingGame.DevTools/AiLinesTool.cs`, `src/RacingGame.DevTools/LimitLabTool.cs` (`LimitLabTool.Envelope`), `src/RacingGame.DevTools/Program.cs`, `tests/RacingGame.Race.Tests/AiLineSourceTests.cs`.
- Tests, dans `tests/RacingGame.Race.Tests/LimitEnvelopeSourceTests.cs`. La mesure est une fonction injectée, pour ne pas dépendre de sa durée :
  - contenu valide : pas de mesure ; contenu absent : une mesure, cache écrit, puis relu par une seconde source ;
  - **révision** : `ProbeRevision` différente dans le contenu, puis dans le cache : mesure refaite, un avertissement qui nomme la révision, cache réécrit avec la révision courante ;
  - gomme, masse hors de la plage, fichier tronqué : même repli, aucune exception.
- Le cache de `LimitLabTool` porte aussi la révision de la sonde dans son nom de fichier.
- Mesures à rapporter : durée de chaque enveloppe, avec tous les cœurs puis avec 4 fils ; pour la Cup et l'IndyCar (gomme par défaut), écart signé de l'enveloppe à 100 % par rapport à la voiture à la borne basse puis à 101 % de la masse, pour `LateralMps2` et `BrakeMps2` (positif = l'enveloppe promet plus) : médiane, p90, maximum. Critère : médiane de l'écart absolu de 2 % au plus à chaque borne ; sinon resserrer la borne au plus large centième qui le tient, sans descendre sous 0,98 ; sinon `Bloqué (échec : plage de masse)`.
- Scénarios d'itération : `./tools/test.ps1 -Palier unit -Only LimitEnvelope` ; `-Palier architecture`.
- Critère de sortie : tests passés, 9 enveloppes écrites et relues, durées dans le compte rendu.
