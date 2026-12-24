# Format d'un retour (version 1)

Racine : le dossier « retours » sous les données utilisateur communes (variable RACINGGAME_USERDATA, sinon %APPDATA%\RacingGame ; voir HostPaths).
Un dossier par signalement : retours/AAAAMMJJ-HHMMSS_vehicule_circuit/ (suffixe -2, -3 si le nom existe).

| Fichier | Écrit par | Contenu |
|---|---|---|
| retour.json | jeu | contexte du signalement (ci-dessous), écrit en dernier : sa présence dit que le dossier est complet |
| voix.wav | jeu | PCM 16 bits mono, 16 000 Hz (rééchantillonné si le micro impose une autre cadence) ; absent si appui court ou pas de micro |
| essai.rgreplay (+ essai.rgreplay.rubber.bin) | jeu | essai en cours, du départ jusqu'au relâchement ; absent si l'enregistrement n'est pas possible |
| capture.png | client | image au moment de l'appui ; peut manquer |
| texte.txt | outil | transcription |
| telemetrie.csv | outil | télémétrie du rejeu autour du pas signalé (`DevTools --retour`, [README](README.md)) |

retour.json, clés en camelCase, unités SI sauf mention :

```json
{
  "version": 1,
  "createdAt": "2026-12-24T18:30:00+01:00",
  "vehicleId": "...",
  "stageId": "...",
  "commit": "40 caractères, ou null",
  "simulationHz": 1000,
  "markStep": 12345,
  "releaseStep": 16789,
  "lap": 2,
  "stationMeters": 1532.4,
  "positionMeters": [0, 0, 0],
  "speedKmh": 182.3,
  "gear": 4,
  "audio": "voix.wav ou null",
  "replay": "essai.rgreplay ou null",
  "capture": "capture.png",
  "others": [ { "index": 3, "positionMeters": [0, 0, 0], "speedKmh": 170.0, "distanceMeters": 12.5 } ]
}
```

markStep est le pas simulé à l'appui, dans la numérotation du replay. others liste les autres voitures à moins de 100 m au moment de l'appui. Une valeur inconnue vaut null.
