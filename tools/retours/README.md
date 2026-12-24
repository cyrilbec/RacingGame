# Retours en jeu

Traite, après la session, les signalements faits au volant (format des dossiers : [FORMAT.md](FORMAT.md)).

## Installation

Une fois, avec réseau : `./tools/retours/installer-whisper.ps1` (`-Modele medium` pour le modèle plus précis, plus lent, 1,5 Go au lieu de 490 Mo). whisper.cpp et le modèle vont dans `%LOCALAPPDATA%\RacingGame\whisper`, hors de Git, empreintes SHA-256 vérifiées. La transcription se fait ensuite hors ligne ; le modèle medium, s'il est installé, est préféré.

## Usage

- `python -I tools/retours/traiter.py` : transcrit les nouvelles voix (texte.txt), puis affiche le rapport des signalements non traités et l'écrit dans retours/rapport.md.
- `--tous` : inclut les signalements traités.
- `--marquer-traite <nom> [<nom>...]` : marque des dossiers comme traités (fichier traite.txt dans le dossier).
- `--dossier <racine>` : autre dossier « retours » que celui des données utilisateur (`RACINGGAME_USERDATA`, sinon `%APPDATA%\RacingGame`).

Pour retranscrire un signalement, supprimer son texte.txt.

## Avec l'agent

Dire à l'agent : **« traite mes retours »**. Il suit cette marche :

1. Lancer `python -I tools/retours/traiter.py`.
2. Pour chaque signalement : lire le texte et la capture ; en cas d'avertissement de commit, tenir compte de l'écart avec le code actuel.
3. Rejouer l'essai jusqu'au pas signalé avec la commande de [rejeu](#rejeu-dun-signalement).
4. Corriger ; un mot douteux dans la transcription se demande à l'utilisateur.
5. Marquer le signalement traité.

## Rejeu d'un signalement

Depuis la racine du dépôt, `<dossier>` étant celui que nomme le rapport :

```powershell
dotnet run --project src/RacingGame.DevTools -c Release -- --retour "<dossier>" [--avant 10]
```

Sans affichage, avec l'hôte et la physique du jeu. Écrit `telemetrie.csv` dans le dossier (un pas par ligne, de `--avant` secondes avant le pas signalé jusqu'au relâchement ; la colonne `mark_s` vaut 0 à l'appui) et imprime un résumé d'une vingtaine de lignes. Analyser le CSV par un script, sans le lire en entier. Compter environ 10 s de chargement, puis un quart de la durée de l'essai jusqu'au relâchement.

Code de retour 1 si le rejeu est refusé (contenu ou version incompatibles, pas de replay) ou si la voiture n'est pas, au pas signalé, à la position, à la vitesse et au rapport de retour.json ; 2 sur un argument erroné. Un avertissement de commit ou de compatibilité annonce que le code ou le contenu ont changé depuis le signalement. Les réglages de simulation du jeu (bord de piste, barrières) sont lus à côté du dossier « retours », sans rien y écrire.

Un rejeu redonne la physique, pas ce que la base de volant a restitué : une remarque sur le retour de force se confirme en roulant.

## Test

`python -I -m pytest tools/retours` (sans whisper ni réseau).
