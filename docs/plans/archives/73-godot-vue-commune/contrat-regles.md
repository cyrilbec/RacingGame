# Contrat — règles du plan 73

Lu par les prompts 01 à 08. Règle de l'utilisateur : les deux clients lisent la même vue ; une exception de lecture ou d'écriture est transitoire et nomme le plan qui la supprime (`docs/ARCHITECTURE.md`, « Frontière client »).

## Classes d'une entrée de table

Tables de `src/RacingGame.Physics.Headless/FrontiereClientScenarios.cs` : `ReadElsewhere`, `ZeroAllowed`, `Marginal`, toute table `PendingPlan*`, toute constante de raison (par exemple `TransitionReason`).

| Classe | Définition | Sort |
|---|---|---|
| H | lu par un publieur de l'hôte (fichier cité dans la raison, qui contient le nom de la feuille) | permanente ; raison préfixée `[hôte]` |
| C | champ de contrat (`Version`, `AttemptId`, `Tick`, `SimulatedSeconds`) | permanente ; raison préfixée `[contrat]` |
| M | mesure : zéro dans la session factice faute de provocation, champ lu par Godot | permanente, inchangée |
| T | lu par Unreal seul, ou seulement par un script ou le client factice, ou raison contenant « transitoire » | à résorber : Godot lit le champ (lots 03 à 07) |
| O | lu par aucun client (préexistant, disposition figée) | hors plan : question ouverte du compte rendu |
| X | lecture de Godot hors vue sans champ de vue correspondant (regex de `materials_look.json`, réglages hors `FrameView`) | hors plan : liste du compte rendu |

Une entrée T sans le mot « transitoire » compte : l'inventaire l'y classe d'après les lectures, pas d'après le texte.

## Grille de décision d'un lot (classe T)

1. Godot calcule aujourd'hui l'équivalent (pendule, réglage lu hors vue, état propre) : il lit la vue à la place et supprime son calcul ou sa lecture ; la valeur affichée ne change pas.
2. Godot n'affiche pas encore la donnée mais a la fonction (surface des adversaires, par exemple) : il l'applique avec ses composants existants, comme Unreal.
3. Il faudrait une fonction nouvelle de rendu ou d'interface : `Bloqué (décision : <champ>)` ; l'orchestrateur le consigne, la liste va aux questions ouvertes. Retirer le champ de la vue exige une version d'API : hors plan.
4. Jamais de lecture factice (champ lu sans effet) pour faire passer un scénario.

## Scénarios (fichier `src/RacingGame.Physics.Headless/FrontiereVueCommuneScenarios.cs`, enregistrés près de « frontière : champs consommés » de `Program.cs`)

- A « frontière : aucune exception transitoire » : échec si une valeur d'une table contient « transitoire » (insensible à la casse) ou si une table `PendingPlan*` existe. Message : table, champ, raison.
- B « frontière : champs lus par les deux clients » : pour chaque clé de `ReadElsewhere` dont la raison ne commence pas par `[hôte]` ou `[contrat]` : échec si son nom en snake_case (conversion de `NativeHeaderWriter`, comme « champs consommés (Unreal) » du plan 72) apparaît dans `Source/**/*.{h,cpp}` d'Unreal hors `Tests/`. Message : champ, fichier Unreal. Une clé `[hôte]` dont la feuille est absente du fichier cité est aussi un échec.
- C « frontière : Godot lit les réglages de vue par la vue » : aucun des jetons de la section « Jetons » de `contrat-inventaire.md` dans les sources de Godot (hors `obj/`, `bin/`). Message : fichier, ligne, jeton.
- Les tables deviennent `internal` ; seul le texte des raisons H et C change (préfixes), jamais une clé ni une valeur de seuil.
