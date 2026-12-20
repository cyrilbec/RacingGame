# RacingGame.Race.Server

Racine de composition du serveur de course (catégorie `serveur`) : seul projet avec `Host` à référencer à la fois `Session` et `AI`. Il dépend de `AI`, `Physics`, `Race.Protocol` et `Session`.

Contenu actuel : `RaceServer`, réduit à son constructeur (une `IRaceConnection`). Le directeur, le monde des IA et `ILocalRaceServer` s'ajoutent au prompt 04 du plan 136.
