# Contrat — règles du plan 75

Lu par les prompts 01 à 06. Règle de l'utilisateur : les deux clients lisent la même vue. Tables de `src/RacingGame.Physics.Headless/FrontiereClientScenarios.cs` : `ReadElsewhere`, `ZeroAllowed`, `Marginal`, constante `DamageReason`.

## Issues d'un champ de `Damage`

| Issue | Définition | Sort |
|---|---|---|
| L | les deux clients affichent la valeur de la vue, sans règle ni seuil, dans une surface d'affichage existante | entrée `ReadElsewhere` retirée |
| M | zéro dans la session factice (choc non provoqué) | entrée `ZeroAllowed` inchangée, jamais touchée |
| U | consommation impossible sans fonction nouvelle, nouvelle touche ou changement d'API | table `DecisionUtilisateur` (ci-dessous), question ouverte du compte rendu |

Ordre d'arbitrage (une seule fois, au prompt 01) : L si une surface existante peut afficher la valeur ; sinon U. Jamais de lecture factice (champ lu sans effet visible) ; jamais de seuil, couleur d'alerte ou texte composé par règle dans le client (le client affiche valeur et unité, `rad` en degrés admis) ; jamais de nouvelle touche (elle passe par l'hôte). Retirer un champ, changer `DamageView` ou ajouter un export : décision U, jamais exécutée.

## Scénarios (fichier `src/RacingGame.Physics.Headless/FrontiereDegatsClientsScenarios.cs`, enregistrés près de « frontière : équivalence dégâts et essuie-glaces » de `Program.cs`)

- D « frontière : dégâts lus par les deux clients » : pour chaque champ feuille `Damage.*` de `DamageView` (parcours par réflexion de `VerifyFields`, `Leaves`, `IsRead` à passer en `internal`) : lu par Godot (`IsRead` sur les sources du client, hors `obj/` et `bin/`) **et** présent en snake_case (conversion de `NativeHeaderWriter`) dans `Source/**/*.{h,cpp}` d'Unreal hors `Tests/` ; absent de `ReadElsewhere` ; absent de `UnrealNotRead` (plan 72) s'il existe. Exception : un champ de la table `DecisionUtilisateur` (clé `Damage.X`, valeur commençant par `décision utilisateur U<n> : `), imprimée en fin de scénario (`    décisions en attente : N`). Échec aussi si une entrée de cette table est lue par les deux clients (périmée) ou sans le préfixe. Message : champ, client manquant.
- E « frontière : dégâts des adversaires » : (1) aucun membre de `OpponentState` (`RacingGame.Session`) dont le type est `DamageState` ou dont le nom contient `Damage` ; sinon `OpponentExtraView` doit porter un membre de même nom (publié) ; (2) `docs/degats.md` contient un titre `## Adversaires` dont le texte contient « dégâts non calculés par la session » et « décision U2 ». Message : constat violé, fichier.
- La table `DecisionUtilisateur` est `internal static readonly Dictionary<string, string>` de `FrontiereDegatsClientsScenarios`, vide si le prompt 01 conclut L pour tous les champs.
- Seules les entrées `Damage.*` de `ReadElsewhere` (et la constante `DamageReason` une fois sans usage) sont retirées de `FrontiereClientScenarios.cs`. Les entrées `ZeroAllowed` restent (issue M). Aucun seuil ni scénario d'équivalence n'est modifié.
