# Contrat : vue, réglages et options de nuit

## `SkyView` (champs ajoutés en fin de structure)

Version : `FrameView.CurrentVersion` 17 → 18, un seul relèvement pour `SkyView` et `LampsView`. Si un autre bloc (plan 64) a pris 18 entre-temps : version suivante.

`Vector3 MoonDirection`, `float MoonDisc`, `float MoonIlluminanceRel`, `Vector3 MoonColor`, `float StarVisibility`, `Quaternion CelestialRotation`, `float EmissiveScale`, `byte TrackLightsOn`. Mode 0 : lune nulle, `StarVisibility` 0, `EmissiveScale` 1, `TrackLightsOn` 0, rotation identité.

## `LampsView` (bloc neuf en fin de `FrameView`)

- `byte PlayerFlags` ; `OpponentFlags` : 31 octets, même mécanisme de tableau en ligne que `OpponentViews` (`FrameView.cs` l.111, l.196).
- Bits : 0 phares, 1 feux arrière, 2 stop, 3 feu de pluie, 4 source de lumière réelle. Le stop du joueur reprend `Dynamics.BrakeLightOn` ; celui d'un adversaire, `OpponentState.BrakeLightOn` (prompt 14, seuil 0,06 de `VehicleSimulator.Readout.cs` l.107).
- Bit 4 : joueur toujours ; adversaires, les N plus proches de la caméra (N = réglage « Lumières des adversaires »).

## Réglages graphiques (`HostRenderSetting`, rangs absolus)

| Rang | Nom | Genre | Défaut |
|---|---|---|---|
| 42 | Ombres des phares | interrupteur | actif |
| 43 | Lumières des adversaires | choix 0, 4, 8, 16, 31 | Godot 8, Unreal 16 (mesurées au prompt 12 : pire cas Long Beach tenu ; cas courant Road Atlanta tenu au budget assoupli de +4,0 ms (initialement +1,0 ms, dépassé par le coût de nuit hors lumières), voir `docs/plans/archives/heure-nuit-saisons-sondes.md`) |
| 44 | Éclairage des circuits | interrupteur | actif |

Rangs 42 à 44 = `F+18` à `F+20` des plans 87 à 92 ; 45 (`F+21`) réservé au plan 90, 46 (`F+22`) au plan 91. Noms d'énumération : `HeadlightShadows = 42`, `OpponentLights = 43`, `TrackLights = 44`.

## Options

- `car.headlights` (groupe voiture) : `Auto` « Automatiques » (défaut, règle `HeadlightsOn`), `Always` « Toujours », `Never` « Jamais ».
- Oiseaux : si le plan 64 est fusionné, nombre d'oiseaux publié = 0 quand le soleil est sous −4°.

## Description de séance

- Feux de la voiture (bloc `lamps`) et `night_lights.json` passent dans la description de spéciale et de véhicule déjà publiée (`SessionInfoBuilder.cs`, `StageSceneDescription.cs`), clés ajoutées sans changer la version.
