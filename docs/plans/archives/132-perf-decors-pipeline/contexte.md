# Chantier « perf-decors-pipeline » — contexte

Conception du plan 132 (campagne `perf-affichage`, plan 4 de la feuille de route). Jamais lu par un prompt. Sources : `artifacts/campagne/perf-affichage/fiche.md` (fait foi), `feuille-de-route.md` (plan 4, § 3 fichiers partagés), `etat.md` (décision A5), plan 128 (`contrat-reglages.md`, `contrat-planning.md`).

## Faits établis (2026-12-16, base `campagne/perf-affichage`)

- Godot ne regroupe rien : chaque `MeshInstance3D` du GLB de Sebring (865 Mo) coûte au moins un appel de dessin par surface visible. `StageVisualLoader.Load` applique `StageMaterials.ApplyScenery` (biais de LOD, fin d'affichage des objets de moins de `SmallSceneryMeters`), puis `StageOccluders.Attach`.
- Le correctif `fix/godot-erreurs-res` a montré que `StageOccluders.Expand` retirait le `//` de `res://` des `#include` : les occulteurs étaient en partie inactifs. La référence « avant » de ce plan est donc mesurée après intégration du correctif, occultation active et coupée (`godot_occlusion_culling=0`), pour isoler son effet.
- `perf_ablation.gd` imprime déjà `dessins` (appels de dessin moyens) et accepte `--set nom=valeur`. `capture-track-render.ps1` n'accepte pas `--set` et ne calcule pas d'écart de pixels.
- Le cœur lit déjà la partie JSON du GLB (`GlbInfo`), sans le binaire : les `min`/`max` des accesseurs `POSITION` et les matrices de nœuds suffisent à calculer les boîtes englobantes en repère monde, donc le classement et le découpage en zones.
- Côté Unreal, `build_map` pose un `StaticMeshActor` par maillage importé (noms d'asset = `nom_asset` du nom glTF, comme `hiddenNodes`) ; Nanite est actif sur l'opaque. Aucune instance (ISM) n'existe dans les scripts d'import. Unreal plante au démarrage en fenêtre sur cette machine (D3D12, préexistant) : preuves Unreal limitées à la compilation, aux tests sans fenêtre et au journal d'import ; mesure d'appels de dessin renvoyée à l'essai final.

## Décisions prises seul

- **Lieu de la règle** (le prompt d'architecture prévu par la feuille de route est tranché ici, sans Opus) : le cœur calcule le plan à partir du JSON du GLB (`SceneryPlanner`, pur, testé) et le publie dans la description de scène (`sceneryPlan`). Les clients l'appliquent sans formule : Godot au chargement, Unreal à l'import. Raison : aucun GLB regroupé versionné (865 Mo, cache d'import invalidé, binaire interdit), règle unique pour deux clients, réversible par un réglage.
- A5 respecté : le seuil « petit » est `SceneRules.SmallSceneryMeters` (plan 128), passé au planificateur par `SessionInfoBuilder` ; la taille de zone est publiée dans le plan (`zoneMeters`), jamais recopiée.
- Seuls les petits objets sont regroupés (fusion par zone de 120 m, un groupe par zone, une surface par matériau ; instanciation si un même maillage apparaît 8 fois ou plus dans une zone). Les grands volumes restent individuels : ils servent d'occulteurs et sont peu nombreux. Le nombre d'appels de dessin des petits objets devient borné par (zones × matériaux), indépendant du nombre d'objets.
- Exclus par le cœur : matériaux de sol, herbe, feuillage, multicouches, route, remplacés par des arbres, translucides (`BLEND`), `KeepFullDetail`, éclairage de nuit émissif ; nœuds cachés, animés (`WindSway`), de visuels mobiles, à nom dupliqué.
- Plage de visibilité : un groupe de petits objets reçoit `distance + zoneMeters` quand `GodotSceneryDistance` est positive (jamais plus tôt qu'avant). Les LOD par objet sont perdus à la fusion (seul le LOD 0 est copié) : arbitrage mesuré par le prompt 08 (image médiane et captures).
- HLOD (maillages de substitution lointains) : hors périmètre, il demande des maillages produits hors ligne. Levier restant si la mesure l'exige.
- Occultation : déjà en place (`StageOccluders`) ; le plan mesure son effet après correctif et exclut les maillages fusionnés des occulteurs (ils ne sont pas des volumes pleins).
- Réglage unique `GodotSceneryBatching` (rang 117, 0 non / 1 oui, préréglage 1 partout, décidé par l'hôte comme au plan 128) : interrupteur de repli et de mesure avant/après. Rangs 118 à 120 restent réservés, inutilisés. Préfixe `Godot` : Unreal applique à l'import, donc sans réglage d'exécution.
- Description de scène : champ `sceneryPlan` ajouté en fin d'enregistrement, **version du JSON inchangée** (additif, le scénario natif exige encore `version == 1` et le plan 131 peut ajouter ses champs).
- Aucune parallélisation : le prompt 07 (Unreal) pourrait recouvrir le 05 (fichiers distincts) mais les deux lancent un moteur ; tout est en série.
- Limite de chargement : le regroupement Godot copie les sommets des petits objets au chargement ; seuil de repli à 10 s (prompt 08). Au-delà, un cache de maillages fusionnés serait le levier.
- Révision après contre-lecture : gain bloquant (`dessins` ≤ 0,85 × avant, repli sur les nœuds si moins de 15 % de décor regroupable), primitives ≤ 1,25 × avant, occulteurs ≥ 0,9 × la référence (décision du coordinateur : le critère d'occulteur n'est pas recopié dans le cœur, ce serait une formule en double), borne ×10 mesurée en fenêtre sur scène synthétique (≤ 1,3), capture avec distance positive.
- Non mesurable ici : appels de dessin Unreal (essai final), apparitions et disparitions des zones à distance, aspect des ombres des objets fusionnés.

## Suite

Plan 131 (précalcul des ombres) touche `StageVisualLoader.cs` : le second à fusionner rebase. Toute nouvelle scène de décor devra rejouer la mesure du prompt 08.
