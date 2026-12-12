# Polices communes

`dashboard.ttf` est la police unique des écrans de bord. Chaque `dashboardDisplay` et `lapTimerDisplay` des véhicules la référence par `"fontFile": "../../fonts/dashboard.ttf"`, chemin relatif au paquet du véhicule. Godot comme Unreal la chargent depuis ce dossier, ce qui donne le même rendu dans les deux clients.

- Format : TrueType (`.ttf`), sous licence libre redistribuable avec le jeu (OFL ou Apache 2.0, par exemple). Elle doit couvrir le français (accents, « », °, ·, —).
- Le fichier n'est pas encore fourni. Tant qu'il manque, chaque client affiche un avertissement au chargement et dessine avec sa police par défaut.
- Godot accède à ce dossier par `res://fonts`, une jonction créée par `tools/content/link-content.ps1`.
- La police `sevenSegment` des chiffres de chrono n'utilise aucun fichier : elle est dessinée en polygones (docs/ARCHITECTURE.md, « Spécification des primitives »).
