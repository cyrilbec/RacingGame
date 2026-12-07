# Contrat : vue, options et réglage des saisons

## `SeasonView` (bloc neuf en fin de `FrameView`, version + 1)

- `byte Mode` (0 = végétation d'aujourd'hui, 1 = selon la date) ; `float GrassGreen01` ; quatre tableaux en ligne de 32 octets (mécanisme d'`OpponentViews`), indexés par le rang de l'essence dans `species.json` : `Leaf`, `Autumn`, `Bloom`, `SpringFlush` (0 à 255 ↔ 0 à 1).
- Mode 0 : `Leaf` 255, les autres 0, `GrassGreen01` 1.
- Mode 1 si `Sky.Mode` = 1, l'option `time.season` vaut `Date` et F+22 est actif.
- Calculé une fois par jour local (changement de `LocalDayNumber`), pas à chaque image.

## Options

- `time.season` (groupe `time`) : `Date` « Selon la date » (défaut), `Summer` « Feuillage actuel ».
- `weather.temperature` (groupe `weather`) : Integer de −5 à 45 °C, pas de 1 ; remplace la valeur par défaut de 20 °C de la chronologie (`WeatherPublisher.cs` l.72-75) quand la chronologie n'en fournit pas.
- `weather.climate` : Toggle « Proposer d'après le climat », actif ; s'il est actif, un changement de date, d'heure ou de circuit écrit la proposition dans `weather.preset` et `weather.temperature`.
- `weather.propose` : Command « Proposer d'après le climat » (même écriture, à la demande).
- Circuit sans bloc `climate` : pas de proposition (options inchangées).

## Réglage graphique

F+22 « Végétation saisonnière », interrupteur actif par défaut (rang réservé par le plan 89).
