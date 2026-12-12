# Contrat — politique d'évolution du contrat d'hôte

Lu par les prompts 02 et 03. Texte à porter dans `docs/ARCHITECTURE.md`, nouvelle sous-section « Évolution du contrat » sous « Frontière client » (puces, reformulation libre, sens inchangé).

- Changements additifs seulement : un champ s'ajoute en fin de structure (`FrameView`, structures C de `rg_host.h` protégées par `struct_size`), une clé s'ajoute au JSON de description ; jamais de réordonnancement, de changement de type ni de renommage.
- `FrameView.CurrentVersion` s'incrémente quand la disposition binaire de `FrameView` change (champ ajouté, taille d'un bloc modifiée).
- `RG_API_VERSION` s'incrémente quand une fonction `rg_*` est ajoutée ou change de signature, ou quand une structure C change autrement que par un ajout en fin protégé par `struct_size`.
- Ajout en fin de structure protégé par `struct_size`, clé JSON ajoutée : aucune version ne change ; le changement est noté dans l'historique du README de l'hôte.
- Surface publique de `RacingGame.Host.Contract` et `RacingGame.Host.Contract.Launcher` suivie par `PublicApiAnalyzers` : tout ajout va dans `PublicAPI.Unshipped.txt` (sinon erreur de build `RS0016`) ; à la fin d'un plan, les lignes `Unshipped` passent dans `Shipped`.
- Retrait : d'abord `[Obsolete("Retiré par le plan NNN")]` et une ligne dans `PublicAPI.Deprecated.txt` du projet ; le retrait (`*REMOVED*` dans `Unshipped`) seulement ensuite. Vérifié par « contrat : dépréciations ».
- Documentation : le README de l'hôte ne recopie aucune valeur de version ; il renvoie à `FrameView.CurrentVersion` (`src/RacingGame.Host.Contract/FrameView.cs`) et `RG_API_VERSION` (`src/RacingGame.Host.Native/include/rg_host.h`).
