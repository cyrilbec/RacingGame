# Chantier « frontiere-regle-unique » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Demande

Audit du 2026-12-07 (« les deux clients utilisent-ils la même interface ; un 3e moteur coûterait-il peu ? ») : la frontière tient (contrat unique, API C en parité, 332 champs de `FrameView` lus par les deux clients sans exception, client de référence Python vert), mais trois écarts. Demande de l'utilisateur : « corriger les points 1 à 3 de la frontière client ».

## Fiche de cadrage

- **Symptôme** : (1) l'altitude de la chaussée au pied des murs est calculée deux fois, différemment : Godot lit `route.json` lui-même et convertit le repère à la main (`StageMaterials.Walls.cs` l.34-75) ; Unreal la recalcule à l'import depuis les sommets des maillages de route du GLB (`tools/unreal/rg_wall_ground.py`), mêmes constantes recopiées (2 m, 24 m). Aucun contrôle ne le voit : la liste des fichiers de contenu interdits ne s'applique qu'à Unreal, la regex des conversions à la main (`ArchitectureScenarios.HandSwap`) ne reconnaît pas les appels `GetProperty("y")`. (2) Une soixantaine de portages Godot → Unreal recopient des constantes de règle (fenêtre du graphe FFB 2,5 s, âge maximal 0,25 s, durée de notice 1,5 s, nombre de pages, capacités déjà publiées réécrites en littéraux…) qu'un 3e moteur recopierait encore. (3) `docs/contrat-client.md`, « Ce qui reste au moteur », attribue encore au moteur l'audio FMOD, DirectInput et le retour de force, tenus par l'hôte.
- **Réussi si** : scénarios « murs : grille » (cas de référence au bit), « frontière : client Godot sans fichier de contenu », « frontière : constantes de présentation » verts ; « client Unreal sans règle » vert avec les noms supprimés ajoutés ; suite complète et `verify-quick -Client all` verts. Essai en jeu : Long Beach, qualité Haut, Godot puis Unreal : traces à hauteur de roue sur les murs béton au même endroit qu'avant sur Godot, et désormais calées sur l'axe de route sous Unreal ; HUD (graphe FFB, notice, suspensions, écrans de bord) inchangé sur les deux.
- **Priorité** : frontière commune (règle codée une fois), puis aucun changement visible sous Godot, puis durée.
- **Hors périmètre** : mises en page du HUD et des écrans de bord publiées comme données (option écartée par l'utilisateur) ; particules, émissions et gerbes (plan 81) ; algorithmes recopiés (champ de nuages `CloudField`, film d'eau `WaterFilm`, brins d'herbe) : à planifier ensuite ; identifiant de moteur ouvert (`HostEngine`).

## Options (point 2), décision de l'utilisateur le 2026-12-07

| Option | Décision |
|---|---|
| Constantes de règle dans le contrat (+ `#define RG_*`), contrôle anti-recopie ; couleurs, marges, shaders restent au moteur | **retenue** |
| Idem + mises en page HUD et écrans de bord publiées par l'hôte | écartée : ~10 prompts, risque visuel sur deux moteurs |
| Inventaire + garde-fou seul | écartée : la dette reste |

## Décisions de conception

- Point 1 : source = axe de route (algorithme Godot, déjà validé à l'œil), car l'hôte n'ouvre pas le GLB. Calcul pur dans `RacingGame.Frontend/Scene`, publié par la description de spéciale : objet du contrat pour Godot (`StageSceneInfo`), champ JSON de `rg_content_describe_stage` pour l'import Unreal (le moteur en a besoin à l'import, sans hôte). Repère : plan du sol des tampons de l'hôte (même convention que `VergeMap` et `GroundFieldOriginMeters`, X = -y, Z = -x), seul repère que les deux clients consomment déjà pour une grille : aucun shader ne change. Conversion par `EngineCoordinates`, jamais à la main.
- L'encodage reste propre au moteur : Godot `Image.Format.Rf` (m), Unreal TGA 16 bits normalisé (code 0 = inconnu).
- Point 2 : l'inventaire (prompt 05) précède la liste ; le mécanisme (prompts 06-07) n'en dépend pas. Règle de tri dans `contrat-constantes.md`.
- Point 3 : documentation, au prompt de finalisation.

## Pré-mortem

- Murs d'Unreal différents (axe au lieu des sommets de route, routes en dévers) → essai en jeu Unreal à Long Beach, prompt 03 noté `— essai en jeu`.
- JSON trop gros (grille de Long Beach) → altitudes en base64 float32 ; prompt 01 journalise la taille pour long_beach.
- Godot change d'aspect → cas de référence au bit égal à l'ancien algorithme (prompt 01), essai en jeu Godot au prompt 02.
- C++ Unreal non compilé par l'agent → `verify-quick -Client all` au dernier prompt, `prepare.ps1` avant l'essai.
- Constante mal triée (rendu classé en règle ou l'inverse) → table relue au prompt 06 ; la règle de tri est écrite.
