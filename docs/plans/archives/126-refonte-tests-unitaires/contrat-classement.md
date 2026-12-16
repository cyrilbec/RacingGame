# Contrat — classement des contrôles

Lu par les prompts 01, 05, 06, 07, 08, 09, 10, 11, 12 et 13. Un prompt peut ajouter une colonne ou une valeur de `note`, pas renommer ni retirer.

## Fichiers du plan

- `controles-avant.txt` : sortie de `RG_LIST=1` de la suite (sans `--bench`), une ligne par libellé, prise au prompt 01 avant toute modification. C'est la référence anti-régression du plan.
- `inventaire.tsv` : une ligne par site d'enregistrement `c.Run(...)` des `Registres/*Checks.cs`, séparateur tabulation, UTF-8, première ligne = en-têtes. Les boucles `foreach` sont un seul site.
- `inventaire.md` : synthèse (décomptes par catégorie et par cible, lots, règles d'architecture, cas limites tranchés avec leur raison).
- `inventaire.py` : le script qui produit le `.tsv` (relançable, il relit les registres).

## Colonnes de `inventaire.tsv`

| Colonne | Contenu |
|---|---|
| `registre` | fichier de `Registres/`, sans chemin |
| `modele` | premier argument de `c.Run`, tel qu'écrit (littéral ou chaîne interpolée) |
| `labels` | nombre de libellés de `RG_LIST` produits par le site (1 hors boucle) ; la somme égale le nombre de lignes de `controles-avant.txt` |
| `classe` | classe `*Scenarios` ou `*Checks` appelée (la première) |
| `categorie` | `unitaire`, `architecture` ou `reste` |
| `cible` | voir ci-dessous |
| `harness` | `oui` si le corps utilise un type de `RacingGame.Harness` hors `HarnessLoader`, sinon `non` |
| `lot` | `A` ou `B` pour les sites `unitaire` de Physics, vide sinon |
| `statut` | `a-porter` ; puis `migre` (porté, ancien site retiré) ou `retire` (garde-fou de compilation) ; `reste` pour la catégorie du même nom |
| `test` | nom complet du test xUnit (`Projet.Classe.Methode`) une fois migré |
| `note` | cas limite, raison, échec préexistant |

## Catégories

- **`reste`** : sort du périmètre du plan, le site reste dans l'ancienne suite. Cible : `simulation` (circuit, tour, longue boucle de pas), `natif`, `bout-en-bout` (processus, tube nommé, client de référence, hôte rejoué), `banc` (horloge, cadence), `build` (`GardeFousScenarios.Verify`, qui lance `dotnet build`). Tout site qui contient un marqueur de la liste ci-dessous est `reste`.
- **`architecture`** : lit des sources, des projets, des en-têtes, des JSON de contenu, ou réfléchit sur des assemblages, sans exécuter de session. Classes concernées : `ArchitectureScenarios`, `Frontiere*Scenarios`, `ContratHote*Scenarios`, `HoteCalculeScenarios`, `WallGroundScenarios` pour sa partie de source, `FrontiereDoublonsScenarios`. Cible, une seule :
  - `compilation:<code>` : un garde-fou de compilation couvre déjà la règle (RG0001, RS0030, RG0006 et autres) ; le site est retiré, la raison citée ;
  - `analyseur:<RGnnnn>` : règle sur du C# d'un seul projet, déjà portée par un analyseur ou à créer (prompt 04) ;
  - `test:<raison en une ligne>` : test d'architecture. Raison type : lit des fichiers autres que du C# compilé du projet.
- **`unitaire`** : tout le reste. Cible : l'assemblage qui porte le test, un parmi `Physics`, `Session`, `AI`, `ForceFeedback`, `Controls`, `Audio`, `Frontend`, `Host`. On prend l'assemblage le plus haut dans cet ordre de dépendance parmi ceux dont le corps utilise un type : Physics, puis Session, puis AI et ForceFeedback, puis Controls, Audio et Frontend, puis Host.

## Marqueurs qui font un `reste`

Cherchés dans la méthode appelée, ses aides transitives du projet Headless et sa classe :

- circuit : `LoadStage`, `c.Sebring`, `SebringStage`, `StageSetup` chargé, `FlatTrack` allongé de plus de 2 000 pas ;
- tour ou course : `LapDriver`, `ScriptedDriver`, `RollingStart`, `ReplayLapRecorder`, `.rgreplay`, `replays/` ;
- processus et canaux : `Process.Start`, `ProcessStartInfo`, `NamedPipe`, `dotnet build` ;
- temps : `Stopwatch`, `Thread.Sleep`, `Task.Delay`, `SpinWait`, `HeadlessEnvironment.Until`, `RealtimePhysicsLoop`, `VirtualClock` avec boucle de plus de 2 000 pas ;
- natif : `RacingGame.Host.Native`, `Exports`, `NativeHost`, `rg_host_` ;
- hôte rejoué : `GameHost` avec plus de 2 000 `Tick` ; `HoteReferenceScenarios`, `ReferenceClientScenarios`.

Un site sans marqueur mais dont la lecture montre plus de 2 000 pas de simulateur (boucle `for` ou `while` appelant `Step(` ou `Tick(`) est aussi `reste:simulation`. Un doute se tranche à la lecture, la raison va dans `note`.

## Lots

Les sites `unitaire` de Physics se répartissent en deux lots de volume voisin (nombre de `labels`), par registre entier : A pour le prompt 07, B pour le prompt 08.

## Convention de nom d'un test

- Classe `<Registre sans « Checks »>Tests` par registre porté, dans `tests/RacingGame.<Cible>.Tests/`, un fichier par registre, deux s'il dépasse 400 lignes.
- Méthode : `<Classe>_<Methode>` en PascalCase, avec un suffixe de cas pour un `Theory`.
- `[Fact(DisplayName = "<ancien libellé>")]` ; pour un `Theory`, le libellé modèle avec `{0}`.
