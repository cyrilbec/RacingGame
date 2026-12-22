# RacingGame.Race.Dedicated

## Rôle

Programme console du serveur de course dédié (catégorie `serveur`). Il charge le circuit et les véhicules sans l'hôte, compose `RaceServer` sur `UdpRaceHost` et avance la course sur l'horloge murale. Il ne référence ni l'hôte, ni un client, ni FMOD, ni DirectInput. Architecture : [ARCHITECTURE.md, « Multijoueur UDP (plan 140) »](../../docs/ARCHITECTURE.md#multijoueur-udp-plan-140).

## Lancement

Depuis la racine du dépôt :

- Windows : `dotnet run --project src/RacingGame.Race.Dedicated -c Release -- server.json`
- Linux : `dotnet build src/RacingGame.Race.Dedicated -c Release -r linux-x64`, puis lancer le binaire produit avec `server.json`.

Sans argument, le programme lit `server.json` dans le dossier courant. Arrêt : Ctrl+C, ou la ligne `q` sur l'entrée standard. Au démarrage, il affiche l'adresse d'écoute et le code de connexion à donner aux clients.

## Pare-feu

Ouvrir le **port UDP** choisi (`port`, 47800 par défaut) dans le pare-feu de la machine serveur (Windows : autoriser le programme à la première écoute, ou une règle entrante UDP ; Linux : `ufw allow 47800/udp` ou équivalent).

## server.json

Un champ inconnu ou une valeur hors bornes est refusé avec un message et le code de sortie 2. JSON à virgules finales et commentaires `//` acceptés.

```jsonc
{
  "content": "content",      // dossier du contenu, relatif à server.json
  "stage": "sebring",        // identifiant du circuit (stages/<id>/stage.json)
  "laps": 10,                // 1 à RaceFormat.MaxLaps
  "ai": 14,                  // adversaires pilotés par le serveur
  "aiVehicle": "porsche_992_gt3_cup",
  "hz": 1000,                // 400, 800, 1000 ou 2000
  "port": 47800,             // 0 : port choisi par le système, affiché
  "maxHumans": 2,            // humains acceptés ; ai + maxHumans <= participants max
  "weather": "Dry",          // préréglage météo (noms de WeatherPreset)
  "rubber": 0.5,             // gomme initiale, de 0 à 1
  "key": null,               // clé de partie en base32 (26 caractères) ; null : tirée au démarrage
  "bind": "0.0.0.0",         // adresse d'écoute
  "aiLevel": 80,             // rythme des IA, de 0 à 100 (100 : la limite de la voiture sur ce circuit ; 0 : environ 10 % plus lent)
  "aiSeed": 1,               // graine des personnalités des IA (entier >= 0)
  "aiCache": "cache/ai"      // dossier de cache des lignes de repli des IA, relatif à server.json ; absent : AiLineSource.DefaultCacheDirectory
}
```

Les valeurs ci-dessus sont celles d'un exemple ; le défaut de chaque champ est celui de `ServerConfig.cs`.

## Vérification

`DedicatedServer` vérifie les tours des humains par re-simulation (`LapVerifier`). Une course lancée contre ce serveur doit afficher les tours vérifiés en fin de course.
