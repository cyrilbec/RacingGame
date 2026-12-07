# Contrat : vue, réglages et options de nuit

## `SkyView` (champs ajoutés en fin de structure, version de `FrameView` + 1)

`Vector3 MoonDirection`, `float MoonDisc`, `float MoonIlluminanceRel`, `Vector3 MoonColor`, `float StarVisibility`, `Quaternion CelestialRotation`, `float EmissiveScale`, `byte TrackLightsOn`. Mode 0 : lune nulle, `StarVisibility` 0, `EmissiveScale` 1, `TrackLightsOn` 0, rotation identité.

## `LampsView` (bloc neuf en fin de `FrameView`)

- `byte PlayerFlags` ; `OpponentFlags` : 31 octets, même mécanisme de tableau en ligne que `OpponentViews` (`FrameView.cs` l.111, l.196).
- Bits : 0 phares, 1 feux arrière, 2 stop, 3 feu de pluie, 4 source de lumière réelle. Le stop du joueur reprend `Dynamics.BrakeLightOn` ; celui d'un adversaire, son frein > 0,06 (même seuil que `VehicleSimulator.Readout.cs` l.107).
- Bit 4 : joueur toujours ; adversaires, les N plus proches de la caméra (N = réglage « Lumières des adversaires »).

## Réglages graphiques (`HostRenderSetting`, rangs réservés)

| Rang | Nom | Genre | Défaut |
|---|---|---|---|
| F+18 | Ombres des phares | interrupteur | actif |
| F+19 | Lumières des adversaires | choix 0, 4, 8, 16, 31 | Godot 8, Unreal 16 (corrigés par la sonde A) |
| F+20 | Éclairage des circuits | interrupteur | actif |

F+21 est réservé au plan 90, F+22 au plan 91.

## Options

- `car.headlights` (groupe voiture) : `Auto` « Automatiques » (défaut, règle `HeadlightsOn`), `Always` « Toujours », `Never` « Jamais ».
- Oiseaux : si le plan 64 est fusionné, nombre d'oiseaux publié = 0 quand le soleil est sous −4°.

## Description de séance

- Feux de la voiture (bloc `lamps`) et `night_lights.json` passent dans la description de spéciale et de véhicule déjà publiée (`SessionInfoBuilder.cs`, `StageSceneDescription.cs`), clés ajoutées sans changer la version.
