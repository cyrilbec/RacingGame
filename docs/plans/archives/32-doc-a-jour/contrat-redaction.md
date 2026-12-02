# Contrat — règles de rédaction et de restructuration

Lu par les prompts 03, 05, 06, 07 et 08.

## Règles (texte à reprendre dans `docs/regles-agents.md`, section « Documentation », au prompt 03)

- La doc décrit l'état actuel. L'historique (ce qui a été retiré, ce qui a changé, les numéros de plan ou de prompt) reste dans les commits et les plans. Pas de lien vers `docs/plans/archives/`.
- Pas de renvoi `fichier:ligne` : on cite le fichier et le symbole.
- Une section vise 800 mots au plus. Au-delà, on la découpe en `###` par sujet.
- Une ligne vise 150 mots au plus. Une cellule de tableau longue devient une liste sous un titre.
- Un fait a une seule source. Les autres documents renvoient par lien vers sa section.
- `python -I tools/check_docs.py` passe après toute modification de doc.

## Garde-fous de restructuration (prompts 05 à 08)

- **Aucune valeur perdue.** Le multiset des nombres (motif `\d+([.,]\d+)?`) de chaque fichier touché est identique avant et après, hors numéros de plan ou de prompt et dates retirés. Pour une valeur déplacée vers un autre fichier, on compare la somme des fichiers. Le compte rendu donne les deux décomptes.
- **Noms gardés.** Les noms de paramètres, de clés de manifeste, de symboles et de scénarios ne changent pas.
- **Liens réparés.** Un titre renommé, ou une section déplacée, entraîne la correction de tous les liens qui le visent (`check_docs.py` les signale).
- **Historique retiré.** Une phrase « retiré », « auparavant » ou « plan N » est supprimée si elle ne décrit plus rien d'actuel. Si elle porte une contrainte actuelle (« la clé X est refusée au chargement »), on la reformule au présent.
- **Titre daté.** Un titre de mesure datée (« Recalage sur télémétrie MoTeC (2026-11-24 …) ») garde sa date : c'est une donnée de mesure, pas de l'historique.
