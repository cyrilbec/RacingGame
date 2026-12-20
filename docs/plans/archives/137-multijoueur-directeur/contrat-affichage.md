# Contrat — statut de course et HUD

Lu par les prompts 05 et 06. Règles : `docs/ARCHITECTURE.md`, « Frontière client » ; procédure `src/RacingGame.Host/README.md#ajouter-un-champ-à-frameview`. L'hôte compose tous les textes ; les clients ne font que les dessiner.

## Session (prompt 05)

- `RaceStatus` (Session, struct publique) : `bool Active`, plus une copie champ à champ de `StandingsTable` (`contrat-directeur.md`), et `long LastWarningStep`, `long LastPenaltyStep`, `byte LastPenaltyKind` (0 aucun, 1 départ anticipé, 2 limites de piste), `long GreenStep` (−1 avant), `byte PlayerFinishOrder` (0 avant l'arrivée).
- `RaceStatusTracker` (Session/Race) : reçoit `OnStandings` et les `RaceEventMessage` par `RemoteCarSet` (qui délègue), copie la table du créneau puis rend le créneau au pool ; tient les champs « Last… » à partir des événements du participant 0. `Reset` remet `Active` à faux. Aucune allocation.
- `PublishedStep.Race` (`RaceStatus`, `init`), écrit à chaque pas par `PhysicsSession` ; `PublishedStep.SameAs` le compare (méthode `SameAs` de `RaceStatus`, à cause du tableau en ligne).
- Partie libre : `Active` reste faux, aucun champ ne change.

## Textes du HUD (prompt 05)

`RaceHudComposer` (Host/Presentation), appelé par `HudPublisher`, écrit des textes UTF-8 dans des tampons fixes, sans allocation, nombres au format français, virgule décimale écrite explicitement, sans culture implicite (suivre les aides de formatage de `HudPublisher`).

- `Position` : « P3/9 » (position du participant 0 / `Count`).
- `Lap` : « Tour 2/5 » avec min(C + 1, N) ; « Arrivée » une fois le joueur arrivé.
- `GapAhead` : « Devant +1,2 s » (une décimale), « Devant +1 tour », « Devant +2 tours » ; vide en tête ou avant le départ.
- `Penalty` : « Pénalités +5 s · limites 2/3 » ; la partie pénalités n'apparaît que si `PenaltyMs` > 0, la partie limites que si `Warnings % 3` > 0 ; vide sinon.
- `Banner` et sa couleur, par priorité décroissante (le premier qui s'applique) :
  1. joueur arrivé : « ARRIVÉE — P{position finale} », blanc ;
  2. pénalité de moins de 3 s : « PÉNALITÉ +5 s — départ anticipé » ou « PÉNALITÉ +5 s — limites de piste », rouge ;
  3. avertissement de moins de 3 s : « LIMITES DE PISTE — AVERTISSEMENT {((Warnings − 1) % 3) + 1}/3 », orange ;
  4. damier : « DRAPEAU À DAMIER », blanc ;
  5. bleu : « DRAPEAU BLEU », bleu ;
  6. jaune : « DRAPEAU JAUNE », jaune ;
  7. vert : « DRAPEAU VERT », vert ;
  sinon pas de bandeau. Pas de bandeau pendant `Grid` et `Lights`.
- `Lights` : visibles en `Grid` et `Lights`, nombre allumé = `LightsOn`.
- **Tour du classement** : 10 lignes au plus, « {position,2} {nom,-14} {écart} ». Nom : « Vous » pour le participant 0 ; pour une IA, le nom d'affichage de son véhicule (`SessionInfo`, `VehicleInfo`) tronqué à 14 caractères. Écart au leader : « Tête », « +12,3 s », « +1 tour », « +2 tours » ; une voiture arrivée garde son écart d'arrivée. Si le joueur est au-delà de la 10ᵉ place, la 10ᵉ ligne est la sienne. Indice de la ligne du joueur dans `StandingsHighlight` (255 si absente).
- Option `hud.standings` (`OptionCatalog.Hud.cs`, bascule, défaut vrai, libellé « Classement de course ») : masque la tour seulement.

## Contrat de frontière (prompt 06)

- `RaceHudView` (Host.Contract, `Pack = 4`), champ `FrameView.Race`, et son miroir `rg_race_hud_view` dans `rg_frame_view.h` ; `FrameView.CurrentVersion` + 1.

| Champ | Type | Sens |
|---|---|---|
| `Visible` | byte | course en cours (`RaceStatus.Active`) |
| `LightsVisible`, `LightsOn` | byte | feux, 0 à 5 allumés |
| `Position`, `Lap` | Utf8Text16 | textes ci-dessus |
| `GapAhead` | Utf8Text32 | |
| `Penalty`, `Banner` | Utf8Text64 | |
| `BannerColor` | HudColor | |
| `BannerVisible` | byte | |
| `StandingsVisible`, `StandingsCount`, `StandingsHighlight` | byte | |
| `StandingsLines` | `RaceStandingLines`, `[InlineArray(10)]` de Utf8Text32 | |

- `RaceHudComposer` remplit `view.Race` ; `Visible` = 0 en partie libre et pendant un rejeu.

## Clients (prompt 06)

Disposition identique dans les deux clients, en proportion de la hauteur de l'écran h :

- feux : 5 disques de diamètre 0,05 h, espacés de 0,065 h, centrés en haut (centre à 0,12 h) ; rouges allumés, gris sombres éteints ;
- bandeau : centré à 0,22 h, police 0,04 h, couleur `BannerColor`, fond noir à 50 % ;
- position et tour : en haut à droite, police 0,045 h, l'une sous l'autre, puis `GapAhead` et `Penalty` en 0,025 h ;
- tour du classement : à gauche, à partir de 0,25 h, police monospace 0,022 h, fond noir à 40 %, ligne `StandingsHighlight` en jaune.
- Godot : `MinimalHud.Race.cs` (classe partielle de `MinimalHud`), nœuds créés une fois dans `_Ready`, textes mis à jour seulement s'ils changent (comme les autres textes du HUD).
- Unreal : dessin dans `RacingHud.cpp` (Canvas, `FHudPainter`), textes recomposés seulement s'ils changent (`RacingHudTexts`).
- Aucun client ne calcule une position, un écart ou une couleur : il lit `FrameView.Race`.

## Contrôles

- `frontière : champs consommés` : chaque champ de `RaceHudView` est lu par les deux clients.
- `hote-reference.txt` : seuls les champs nouveaux apparaissent (partie libre : `Race` constant). Régénérer par `RG_HOTE_REFERENCE=write` (avec `src/RacingGame.Host` sans modification non commitée) et vérifier par script que tous les champs anciens gardent leurs empreintes, image par image.
- `Allocations` côté hôte : 0 octet par `Tick` en course.
