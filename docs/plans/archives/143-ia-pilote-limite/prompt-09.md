# Prompt 09 — Revue

Modèle : Sonnet, thinking high (revue)

Contrats à lire : [contrat-fichiers.md](contrat-fichiers.md), [contrat-parts.md](contrat-parts.md), [contrat-hors-ligne.md](contrat-hors-ligne.md), [contrat-scenarios.md](contrat-scenarios.md).

- Objectif et périmètre : relire le code du plan (`git diff` depuis le commit de création du plan, sans `content/`, sans les changements venus de `feature/ia-indycar-rythme`) et corriger, ou signaler :
  - signes et unités : décalage positif à gauche contre décalage de couloir positif à droite, courbure, cap, similitude sous μ ;
  - ρ et μ : jamais au-dessus de 1 ; aucun chemin où le niveau change la commande au lieu de la seule vitesse visée ;
  - pilote historique : toute opération ajoutée sur son chemin quand `Limit` est nul ;
  - allocations, entrées-sorties et recalcul de profil dans le pas ;
  - données partagées : `LimitCourse` immuable, aucun tableau modifiable partagé entre fils ;
  - péremption : aucun chemin ne lit une ligne ou une enveloppe, du contenu, du cache ou d'un état de reprise, sans comparer révisions et empreintes ;
  - `AiLineSource` et `LimitEnvelopeSource` : exceptions, écriture simultanée du cache, texte des avertissements ;
  - jeu empaqueté : les dossiers `ai/` des circuits et des véhicules (lignes et enveloppes) sont bien copiés par les scripts d'empaquetage du client, du serveur dédié et de l'hôte natif ; sinon, corriger la liste copiée ;
  - compatibilité avec le plan 142 : `Impose`, `OffLineMeters` et la capacité tiennent les conventions du contrat.
- Fichiers de départ : `src/RacingGame.AI/Limit/LimitControl.cs`, `src/RacingGame.AI/AiDriver.Limit.cs`, `src/RacingGame.Race.Server/AiRoster.cs`, `src/RacingGame.Race.Server/AiLineSource.cs`, `src/RacingGame.Harness/AiLimitGenerator.cs`.
- Règles :
  - scénarios et seuils intouchables ;
  - une correction s'accompagne d'un test qui échoue avant et réussit après ;
  - une correction qui change les tours de piste périme les données : ne pas la faire, la signaler avec son effet mesuré sur un couple.
- Scénarios d'itération : `./tools/test.ps1 -Palier reference -Only IaLimite` ; `-Palier reference -Only LimitLong` ; `-Palier unit -Only Limit` ; `-Palier unit -Only AiLineSource` ; `-Palier architecture`.
- Critère de sortie : corrections commitées ou « aucune » ; points ouverts listés.
