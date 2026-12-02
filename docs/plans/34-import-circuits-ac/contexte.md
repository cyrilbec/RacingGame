# Chantier « import-circuits-ac » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Demande

Importer Sebring (mod Assetto Corsa de la Reboot Team, `C:\Projets\RacingGame-ressources\ac_tracks\rt_sebring`) et livrer des outils et une documentation qui importent automatiquement n'importe quel circuit AC. Sebring sert de banc d'essai.

## Fiche de cadrage (réponses de l'utilisateur, 2026-12-02)

- **Symptôme** : un seul circuit livré (Imola, issu d'un GLB Sketchfab). L'outil AC existe mais n'a jamais produit de package livré, n'a aucun test et laisse des étapes à la main (cartes de gomme et de drainage, rangement du GLB, contrôle).
- **Réussi si** : une commande unique convertit un mod AC en package complet comme Imola (route, contact, chrono, murs, décor texturé, cartes `rubber.bin` et `water.bin`), avec un rapport d'audit ; les tests Python sur un mini-mod synthétique passent ; Sebring est livré et la suite complète (`verify-quick.ps1` avec Godot) passe. **Essai en jeu** : Sebring, Porsche 992 Cup, un tour chronométré valide ; roues posées sur le visuel, vibreurs et herbe ressentis là où ils sont dessinés, murs au bon endroit, textures des sols correctes.
- **Priorité** : automatisation et fidélité visuelle (textures en taille d'origine) avant le poids des fichiers.
- **Hors périmètre** : scénario headless dédié à Sebring (les trois contrôles génériques de `verify.ps1` sur chaque circuit livré suffisent) ; voie des stands et limiteur automatique ; `extension/ext_config.ini` (CSP : lumières, herbe, matériaux) ; objets animés (hélicoptères, dirigeable, montgolfières : `.kn5` illisibles déjà ignorés avec avertissement) ; rotation des modèles de `models_*.ini` (signalée, non appliquée).
- **Rangement** : comme Imola. Données (`stage.json`, `route.json`, `terrain.bin`, `obstacles.json`, `rubber.bin`, `water.bin`, `attribution.json`, `materials.json`) suivies par git ; GLB et textures de `materials/` dans `RacingGame-ressources` via `tools/sync-assets.ps1`. Convient tant que le dépôt reste privé (droits du mod non vérifiés, `attribution.json` le rappelle).

## Faits établis (2026-12-02)

- `tools/assetto_corsa/import_ac_track.py` fait déjà toute la conversion : `models_<layout>.ini` (POSITION appliquée, ROTATION ignorée), maillages physiques par préfixe `1KEY`, `surfaces.ini`, `fast_lane.ai`/`ideal_line.ai` ou `--axis`, marqueurs `AC_TIME_n_L/R` et `AC_START_0`, murs `1WALL` en boîtes, décor texturé (`ac_visual.py`, `kn5.py`), `materials.json` pour les sols `ksMultilayer*`.
- Défaut constaté : les clés de surface inconnues ne sont jamais signalées (`collect_geometry` ne remplit pas `unknown`, `main` appelle `classify` avec un dictionnaire jetable), et un maillage dont la clé n'est ni dans `surfaces.ini` ni dans la table est écarté sans message (`keep_physical`).
- Aucun test pour l'outil circuit (seulement `test_ac_car_data.py`, `test_import_ac_car.py`). `verify.ps1` ne lance aucun test Python de `tools/assetto_corsa`.
- Cartes : `--build-drainage-map --stage <id>` (`DrainageMapTool`) et `--build-rubber-map --stage <id>` (`RubberBaselineTool.Build`, un tour IA du véhicule de référence) écrivent `water.bin`/`rubber.bin` et complètent `stage.json`. Données seulement, aucun code C# pour un nouveau circuit.
- `sync-assets.ps1` ne range que `.glb`, `.bank`, `.hdr` ; `-Collect` est refusé dans un worktree. Les textures `materials/*.png|*.jpg` d'un circuit AC seraient aujourd'hui commitées.
- Sebring : layouts `raceday` (voitures garées 250 Mo, tribunes) et `trackday` (avions et montgolfières en instances multiples) ; `rt_sebring.kn5` 857 Mo, `rt_sebring_physics.kn5` 51 Mo ; clés ROAD, EDGE, KERB, PITLANE, LINES, GRASS, SAND, CUT, toutes connues. Le README annonçait un GLB de 195 Mo à `--max-texture 1024`.
- `verify.ps1` lance trois contrôles headless sur chaque dossier de `stages/` : Sebring sera contrôlé dès qu'il y sera.

## Options

| Option | Contenu | Verdict |
|---|---|---|
| Outil durci + doc | Corriger ce qui casse sur Sebring, tests, procédure pas à pas | Écartée : étapes manuelles (cartes, rangement), contraire à « automatiquement » |
| Commande unique (retenue) | Script qui enchaîne import, cartes, contrôle, rangement, rapport ; tests sur mini-mod synthétique ; doc | Choisie par l'utilisateur |
| + stands | Zone de voie des stands et limiteur automatique | Écartée : nouvelle fonction de jeu, hors besoin |

Référence du domaine : les conventions de format des circuits AC (`models_*.ini`, `surfaces.ini`, préfixes `1KEY`, marqueurs `AC_*`, `fast_lane.ai`) sont déjà celles de l'outil ; rien à ajouter.

## Pré-mortem

- Textures d'origine : GLB trop lourd (mémoire Python, import Godot interminable ou en échec), alourdi encore par les voitures garées et tribunes de `raceday`. → Prompt 01 mesure ; un échec bloque le plan (pas de réduction des textures) et revient à l'utilisateur.
- Tour IA invalide sur Sebring : pas de carte de gomme. → Prompt 01 l'essaie ; prompt 04 corrige si la cause est dans l'import, sinon Sebring part sans gomme et c'est signalé.
- `terrain.bin` volumineux dans git (contact à partir de 51 Mo de KN5). → Mesuré au prompt 01, signalé au-delà de 50 Mio (décision à l'utilisateur).
- GLB livré absent de `main` après fusion (resté dans le worktree). → La commande range elle-même dans le magasin de ressources et relie (prompt 06).
- Généralité non éprouvée (un seul mod réel). → Mini-mod synthétique couvrant layouts, axe manquant, point à point, clés inconnues, instances (prompt 02).
- Visuel décalé ou sols faux. → Essai en jeu de la finalisation.

## Décisions

- 2026-12-02 : layout `raceday` pour Sebring (demande de l'utilisateur, après une première version en `trackday`). Identifiant `sebring`.
- 2026-12-02 : textures en pleine définition, sans limite ni repli (demande de l'utilisateur) ; la règle de repli à 2048 px de la première version est retirée.
- 2026-12-02 : prompt 01 lance un import Godot ciblé (hors validation complète) parce que le choix des textures en dépend.
- 2026-12-02 : pas de prompt « Revue » : le plan ne touche ni la physique ni le FFB.
