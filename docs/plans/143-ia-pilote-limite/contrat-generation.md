# Contrat — outil de génération `--ai-limit`

Lu par les prompts 04 et 08. Cœur sans entrée-sortie dans `src/RacingGame.Harness/AiLimitGenerator.cs`, fichiers et affichage dans `src/RacingGame.DevTools/AiLimitTool.cs`, comme `AiLineGenerator` et `AiLinesTool`.

## 1. Commandes

- `--ai-envelopes [--vehicle id] [--force]` : mesure et écrit les enveloppes du contenu ; affiche la durée de chacune (prompt 02).
- `--ai-limit [--stage id] [--vehicle id] [--force] [--seed n] [--threads n] [--pairs n] [--from-scratch]` : traite les couples, `--pairs` de front (2 par défaut), qui se partagent les `--threads` fils par un seul ordonnanceur. Les couples sont lus un par un, au plus `2 × pairs` en mémoire ; les résultats sont livrés dans l'ordre des couples, un à la fois. La durée affichée est celle de chaque couple. Le résultat d'un couple ne dépend ni du nombre de fils ni du nombre de couples de front.
- `--ai-limit --import <dossier>` : part des réglages `<véhicule>-<circuit>[-course].tune` du dossier et saute les étapes 2 et 3. Couloir et parts du départ : tableau du § 8.5 de `docs/mesures/ia-rythme-reel.md`, repris dans une table de l'outil.
- `--ai-limit --report <fichier.md>` : relit les fichiers livrés, sans simuler, et écrit le tableau du § 4.

## 2. Reprise

- État par couple dans `artifacts/ia-limite/<circuit>-<véhicule>/` : révisions et empreintes, étape finie, génération, réglage moyen et meilleur, journal. Écriture dans un fichier temporaire puis renommage.
- Relancer la commande saute les couples dont le bloc est `Usable` ou dont le verdict porte les révisions et empreintes courantes, et reprend un couple interrompu à sa dernière génération. Le résultat est le même qu'en une fois.
- Un état dont une révision ou une empreinte diffère est ignoré, avec un message : le couple repart de zéro.
- Un couple en échec n'arrête pas les suivants. Une annulation arrête les couples en cours, livre dans l'ordre ceux qui sont finis, puis remonte ; relancer reprend chacun.

## 3. Étapes d'un couple

Un relais est **valide** sans perte (`StintRun.Lost`), sans contact et sans sortie (`LimitLapWatch.Contacts` et `Offences` à 0). Conditions du jeu : `OpponentModel`, `TireStart` nul (20 °C, sans couvertures), un tour depuis l'arrêt puis les tours comptés.

0. **Départ à chaud.** Quand le fichier livré porte un bloc `Refined` périmé seulement par la physique, l'enveloppe, la gomme ou la masse (même circuit, même taille de couloir, mêmes révisions), ses réglages servent de départ : relais de contrôle de 3 tours à ses parts, sinon à `LimitLevel.CommonUse`. S'il est valide, les étapes 1 (choix du couloir) et 2 sont sautées ; les étapes 3 à 5 restent. Sinon, ou avec `--from-scratch`, le couple repart de zéro et le journal dit pourquoi. L'état porte `WarmStart` : une reprise ne refait pas le contrôle. `--import` garde la priorité ; `--force` sur un bloc à jour repart de zéro.
1. **Couloir.** Pour une hauteur de vibreur de 0,10, 0,07 puis 0,05 m : couloir (marge 0,1 m, écart aux obstacles 0,3 m, marche 0,08 m), ligne de `LimitLineOptimizer`, relais de 3 tours à `LimitUse(0,92 ; 0,65 ; 1 ; 0,60)`. Garder le plus rapide valide. Aucun : recommencer à `(0,85 ; 0,60 ; 1 ; 0,50)`. Toujours aucun : aller à l'étape 6.
2. **Affinage large.** `LimitRefiner`, 40 générations de 3 tours, valeurs par défaut de `LimitRefineOptions`.
3. **Parts.** Relais de 10 tours pour chaque combinaison de `Lateral` {0,90 ; 0,92 ; 0,95 ; 0,97 ; 1}, `Brake` {0,65 ; 0,72} et `Trail` {0,60 ; 0,70}. Garder la moyenne la plus basse parmi les valides.
4. **Affinage fin.** 20 générations de 4 tours, écarts de tirage 0,12 m, 0,012 et 0,04, conditions du jeu.
5. **Validation.** 10 tours en conditions du jeu. Échec : reprendre le meilleur valide de l'étape 3. Aucun : une seconde graine, puis étape 6. Relever aussi 3 tours à pneus chauds, et 3 tours sous 50 mm/h pour `WetValidated` : les trois relais courent ensemble, journal et bloc écrits dans l'ordre d'une exécution en série ; si le relais sec échoue, les deux autres sont abandonnés dès son premier contact ou sa première sortie.
6. **Cran 2.** Ligne non affinée aux parts communes `LimitLevel.CommonUse` : 10 tours valides → `LimitKind.Optimized`. Sinon `Limit` nul, et `LimitVerdict` donne la raison (perte, nœud, tour).

Le fichier livré porte `LimitRevisions.Current` et les empreintes du calcul. `LimitLevel.CommonUse` part de `(0,85 ; 0,60 ; 1 ; 0,50)`. Le prompt 08 la baisse par pas de 0,05 sur `Lateral` si un couple échoue avec elle, et la garde commune à tous.

## 4. Tableau

Colonnes : circuit, véhicule, cran (affiné, optimisé, historique), meilleur et moyenne des 10 tours, meilleur à pneus chauds, ancien temps (`docs/mesures/ia-lignes.md`), écart à l'ancien, pole et écart quand elle est connue, pluie, parts, raison d'un repli, durée du calcul. En tête : les trois révisions.

Poles, dans `AiLimitTool` : Cup à Sebring 121,667 s ; IndyCar à Long Beach 66,192 s.
