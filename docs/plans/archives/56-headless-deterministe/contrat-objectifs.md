# Contrat — objectifs, critères, garde-fous

## Définition

Déterministe : à commit et SDK identiques, chaque contrôle bloquant rend le même verdict et les mêmes valeurs, quels que soient le nombre de cœurs, la charge, la vitesse de la machine, la culture, le fuseau, le dossier du dépôt, le dossier temporaire, les périphériques branchés, l'ordre d'exécution, le filtre et la répartition.

Efficient : retour rapide, aucun calcul refait sans raison, une commande unique et identique partout.

## Critères de sortie

| Critère | Cible |
|---|---|
| Assertion sur l'horloge murale dans la suite bloquante | aucune (durée, cadence, retard, délai d'attente décisif) |
| `Thread.Sleep` ou échéance qui décide d'un verdict | aucun ; un délai de garde large contre un blocage reste permis |
| Durée murale de la suite headless complète, ici, au repos | divisée par 2 au moins ; objectif 3 |
| Suite complète en une commande `dotnet run` | parallèle par elle-même, sans script PowerShell obligatoire |
| Répartition | indépendante des libellés codés en dur dans `verify.ps1` ; plus de compteur de contrôles isolés tenu à la main |
| Garde automatique | un scénario « architecture » refuse horloge, aléa non semé et culture implicite hors des bancs et adaptateurs déclarés |

Cible de durée manquée : livrer le reste, donner le profil des contrôles restants et ce qu'il faudrait sacrifier ; ne pas sacrifier.

## Preuve de déterminisme

Chaque contrôle affiche ou enregistre de quoi comparer deux passes (verdict, et empreinte des valeurs mesurées si faisable à coût faible). Un script réutilisable dans `tools/` compare les passes et n'affiche que les écarts. Zéro écart entre :

1. cinq passes complètes consécutives ;
2. une passe sous charge CPU saturée ;
3. une passe restreinte à 2 cœurs (affinité) et une à parallélisme 1 ;
4. une passe en culture `fr-FR` et une en `en-US` ou `tr-TR` forcée ;
5. une passe en ordre inversé ou mélangé (graine affichée) ;
6. une passe avec jeux d'instructions réduits (variables `DOTNET_Enable*`), écarts expliqués s'il en reste.

La portabilité entre CPU différents ne se prouve pas sur une seule machine : analyser le risque (fonctions transcendantes de `MathF`/`Math` fournies par le runtime C, FMA, SIMD, JIT à plusieurs niveaux), le réduire si possible sans changer les empreintes, et fournir la commande de comparaison pour une seconde machine.

## Garde-fous

- Aucun seuil ni tolérance élargi, aucune assertion supprimée sans équivalent au moins aussi strict. Fusion de contrôles : tableau de correspondance dans `contexte.md`.
- Fréquences par défaut (physique 1 000 Hz, FFB 360 Hz, autres) : impératives. La suite bloquante vérifie leur configuration et la logique de cadencement en temps virtuel ; la cadence réellement tenue se mesure au banc, aux mêmes seuils. Un écart de cadence se corrige à la source ou se signale.
- Comportement du solveur inchangé : `fingerprints/solver.json` identique, `SolverRevision` intact. Ne jamais lancer `--update-fingerprints`.
- Code de production : seulement des points d'injection (horloge, attente, aléa, dossiers) ou la correction d'un non-déterminisme prouvé par un contrôle qui échoue avant. 0 allocation dans les pas temps réel ; frontière client intacte.
- `content/` en lecture seule ; `.claude/settings.json` intact ; Godot et Unreal : adapter les scripts d'appel seulement.
- Échec préexistant : le signaler ; ne le corriger que s'il vient d'un non-déterminisme du banc.

## Décisions préautorisées

- Sortir les mesures de temps réel et de coût dans un banc explicite (option ou commande dédiée), hors suite bloquante, aux seuils actuels, avec code de retour propre ; `AGENTS.md` précise alors quand il est obligatoire (boucle temps réel, FFB, coût du pas) et que son verdict dépend de la machine.
- Réorganiser le banc : registre déclaratif des contrôles, découpage de `Program.cs`, lanceur multiprocessus, cache de résultats **au sein d'une passe**. Pas de cache entre passes qui pourrait masquer une régression.
- Fixer culture, graines, paramètres du runtime, `global.json`.
- Raccourcir une simulation seulement si la grandeur vérifiée est la même et le seuil inchangé.
- Modifier les règles de validation d'`AGENTS.md`, `docs/regles-agents.md` et des skills pour refléter la nouvelle organisation.
- Plusieurs suites complètes sont nécessaires ici (référence, preuve) ; hors ces étapes, itérer avec `RG_ONLY`.

## Environnement

- Worktree neuf : Godot est dans le dépôt principal, passer `-GodotPath C:\Projets\RacingGame\Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe` et `-ImportAssets` à la première validation complète. Ressource absente du worktree (dossier ignoré par git) : validation partielle à signaler.
- `artifacts/` n'est pas lisible directement : passer par un script qui n'affiche que les résultats.
