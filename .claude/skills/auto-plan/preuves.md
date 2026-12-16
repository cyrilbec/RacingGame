# Prouver sans l'utilisateur

Pour les rédacteurs, implémenteurs et recetteurs d'une campagne `/auto-plan`.

## `contrat-preuves.md`

Un par plan, cité par les prompts qui écrivent une preuve et par la finalisation.

| # | Critère | Niveau | Commande | Attendu (valeur, tolérance) | Sur la base | Exclusif |
|---|---|---|---|---|---|---|
| 1 | … | N2 | … | … | échoue / identique | non / fenêtre / machine |

Suivi d'une section « Essai final » : ce qu'aucune preuve ne couvre, la raison, l'indicateur indirect qui a quand même été contrôlé.

## Échelle de preuves

Prendre le niveau le plus bas qui peut démontrer le critère.

| Niveau | Moyen | Démontre |
|---|---|---|
| N1 | build, `check_plans.py`, `check_docs.py`, scénarios « architecture » et « frontière » | structure, règles |
| N2 | test ciblé (`./tools/test.ps1 -Palier reference -Only <fragment>`, noms par `dotnet test --list-tests`) | physique, règles de jeu, pause, rejeu, hôte, lien |
| N3 | tour d'IA enregistré (`RacingGame.DevTools --ai-lap <véhicule> --stage <id> --record <fichier>`), joué sur la base et sur la branche | effet sur un tour entier : temps, glisses, charges, températures |
| N4 | `--ffb-trace` (Headless) puis `--ffb-replay` (`RacingGame.DevTools`), analysés par script | couple : amplitude, spectre, saturation, discontinuités, cadence |
| N5 | script `tests/godot/verify_*.gd` en `--headless`, commandes simulées | comportement du client |
| N6 | rejeu dans le client (`-- --replay <fichier>`) et captures (`capture-track-render.ps1`, `capture-car-render.ps1`, `-Compare`) | rendu, caméra, interface |
| N7 | `perf-ablation.ps1`, seulement si le plein écran est autorisé et la machine au repos | coût GPU et CPU |

## Sonde manquante

Un critère sans moyen de preuve n'autorise pas « ça devrait marcher ». Dans l'ordre : nouveau scénario ; nouveau `verify_*.gd` ou nouvelle vue de capture ; donnée ajoutée au contrat de frontière pour être observable ; trace CSV dans `artifacts/<tâche>/` résumée par script. Un outil réutilisable va dans `tools/` et son index.

## Ressenti, image, son

- **Ressenti** : traduire en grandeurs avant de coder (« volant mort en entrée » → pente du couple en fonction de l'angle, à telle vitesse, au moins x Nm par degré). La grandeur est la preuve ; le ressenti reste à l'essai final. Prévoir le réglage (paramètre, unité, défaut, valeur de repli) pour ajuster après l'essai sans recoder.
- **Image** : écrire la liste de contrôle **avant** de produire la planche (ce qui doit apparaître, disparaître, rester identique). Mesures de pixels par script quand c'est possible ; sinon un juge distinct de l'auteur (`sonnet`, medium) lit la planche et répond ligne par ligne `oui / non / indécidable`. Une planche Haut par prompt, pas d'Ultra. `indécidable` va à l'essai final.
- **Son** : contrôler les événements et paramètres envoyés au moteur audio ; l'écoute va à l'essai final.

## Contrôles anti-complaisance (recetteur)

1. **Rouge avant vert** : chaque nouveau scénario, copié dans un worktree jetable de la base, échoue pour la raison annoncée (une erreur de compilation seule ne prouve rien si le scénario peut s'écrire sur l'API existante).
2. **Rien d'affaibli** : dans `git diff <base>...HEAD`, aucune assertion retirée, aucun seuil élargi, aucun test passé en `Skip`, aucune empreinte ou cible modifiée sans décision écrite.
3. **Preuve réellement exécutée** : nombre de `PASS` non nul et libellés attendus présents ; un filtre vide ou une capture absente est un échec.
4. **Non-régression** : tests ciblés des fichiers modifiés (`-Only`) ; sans le nouveau bloc de manifeste, empreinte identique au bit.
5. **Préexistant** : un échec se rejoue sur la base avant d'être imputé à la branche ; préexistant, il est signalé, pas corrigé.

## Machine

- Un sous-agent reste dans le worktree reçu : une compilation et un Godot à la fois par worktree. Fenêtre Godot ou mesure de performance et de cadence : seulement dans un prompt ou une recette marqué `exclusif`.
- Processus Godot étranger ouvert : ne jamais le fermer ; pour une preuve exclusive, attendre en arrière-plan.
- Fichiers hors de ceux que le prompt possède : ne pas les modifier, signaler le besoin à la synchro.
- Godot toujours avec un dossier utilisateur isolé (`APPDATA` temporaire), comme `verify.ps1` ; `--quit-after` et attente bornée sur tout lancement.
- Jamais de lancement qui pilote le volant réel : `--headless --controls-simulator` pour les commandes ; une fenêtre ne s'ouvre que pour une capture autorisée.
- Compte rendu : chiffres clés et chemins, jamais un journal ou une trace recopiés.
