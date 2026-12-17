# Prompt 07 — Godot : textes UTF-8 en cache

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-conception.md](contrat-conception.md) (section D).

- Objectif : plus de chaîne allouée par image pour les textes de `Utf8Text32` affichés par le tableau de bord, le HUD minimal et le contrôleur de rejeu. Le contrat de frontière (`src/RacingGame.Host.Contract/`) ne change pas.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Vehicle/DashboardScreen.cs` (`DrawPrimitive`, cas `DashboardPrimitiveKind.Text`, `DashElements.MaxElements`), `src/clients/RacingGame.Client.Godot/Gameplay/MinimalHud.cs` (méthodes qui appellent `.Text()` : météo, braquage, carburant, vitesse, régime, rapport, ligne de circuit), `src/clients/RacingGame.Client.Godot/Gameplay/ReplayController.cs` (`_statusLabel`, `_warning`, `_helpLabel`). Nouveau : `src/clients/RacingGame.Client.Godot/Gameplay/Utf8TextCache.cs`.
- Étapes :
  1. Créer `Utf8TextCache` exactement comme la section D (espace de noms des fichiers voisins de `Gameplay/`).
  2. `DashboardScreen` : un tableau `Utf8TextCache[]` de taille `DashElements.MaxElements` ; `e.FixedText ?? _texts[e.Slot].Read(in view.Text)`.
  3. `MinimalHud`, `ReplayController` : un champ `Utf8TextCache` par texte lu chaque image ; remplacer `x.Text()` par `cache.Read(in x)` ; réaffecter `Label.Text` seulement si la référence de chaîne change. Les textes de `FfbTelemetryHud` et des événements (`RacingGameRoot.cs`, `HostEventKind.*`) sont rares ou diagnostiques : ne pas les toucher.
  4. Les chaînes composées (`$"{hud.Steering.Text()} · {hud.RoadWheels.Text()}"`, `LocalClock`) : ne les reconstruire que si l'un des deux textes a changé, en comparant les références des chaînes en cache ; sinon garder la chaîne précédente.
- Validation : `dotnet build RacingGame.sln -c Debug` puis `./tools/test.ps1 -Palier unit,architecture`.
- Critère de sortie : build et paliers verts ; `git diff --stat` ne montre que les trois fichiers existants et `Utf8TextCache.cs` ; plus aucun `.Text()` d'un champ de `FrameView` dans les chemins par image de ces trois fichiers. Commit.
