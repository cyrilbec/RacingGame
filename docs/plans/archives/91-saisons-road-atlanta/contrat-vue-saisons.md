# Contrat : vue, options et réglage des saisons

## `SeasonView` (bloc neuf en fin de `FrameView`, version + 1)

- `byte Mode` (0 = végétation d'aujourd'hui, 1 = selon la date) ; `float GrassGreen01` ; quatre tableaux en ligne de 32 octets (mécanisme d'`OpponentViews`), indexés par le rang de l'essence dans `species.json` : `Leaf`, `Autumn`, `Bloom`, `SpringFlush` (0 à 255 ↔ 0 à 1).
- Mode 0 : `Leaf` 255, les autres 0, `GrassGreen01` 1.
- Mode 1 si `Sky.Mode` = 1, l'option `time.season` vaut `Date` et F+22 est actif.
- Calculé une fois par jour local (changement de `SkyView.LocalDayNumber`, `FrameView.Sky.cs`, vue version 19), pas à chaque image. `SeasonView` porte la vue à la version 20.

## Options

- `time.season` (groupe `time`) : `Date` « Selon la date » (défaut), `Summer` « Feuillage actuel ».
- `weather.temperature` (groupe `weather`) : Integer de −5 à 45 °C, pas de 1, défaut 20, `OptionApply.NextStart` ; stockée dans `WeatherSettings.Temperature`. Elle alimente la chronologie météo, donc l'affichage et la physique (évaporation) : chemin au [contrat de température](contrat-temperature-physique.md), branché au prompt 14.
- `weather.climate` : Toggle « Proposer d'après le climat », actif ; s'il est actif, un changement de date, d'heure ou de circuit écrit la proposition dans `weather.preset` et `weather.temperature`.
- `weather.propose` : Command « Proposer d'après le climat » (même écriture, à la demande).
- Circuit sans bloc `climate` : pas de proposition (options inchangées).

## Réglage graphique

F+22 « Végétation saisonnière », interrupteur actif par défaut (rang réservé par le plan 89).
