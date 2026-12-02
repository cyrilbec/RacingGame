# Plan 36 — Rendu des voitures : contexte

Jamais lu par un prompt. Conception, décisions, options écartées.

## Fiche de cadrage (validée par l'utilisateur, 2026-12-02)

- **Symptôme** : la carrosserie garde les `StandardMaterial3D` importés du GLB. Elle n'a ni paillettes, ni vernis, ni nacré. Les reflets se limitent au ciel HDR fixe et à la SSR, qui échoue hors champ et au bord de l'écran. Il n'y a pas d'occlusion propre à la voiture : elle paraît « posée ». Aucun état visible : la peinture reste propre sous la pluie, hors piste ou après un choc (seules les formes `dmg_*` bougent). Le MSAA 2× seul laisse scintiller les arêtes brillantes et les pièces fines. Le tonemap est ACES.
- **Réussi si** : chaque prompt de rendu fournit une comparaison avant/après (`captures/rendu-voiture/<tag>-comparaison.png`) que l'utilisateur valide. Il n'y a pas de critère chiffré : l'utilisateur ne veut aucun contrôle automatique. Essai en jeu final : Porsche GT3 R, vue poursuite et cockpit, au sec, sous la pluie et hors piste.
- **Priorité** : qualité visuelle maximale, puis rapidité d'exécution du plan. Le coût GPU est relevé à titre indicatif (`gpu.txt`) mais n'élimine rien.
- **Toutes les voitures** : le joueur et les adversaires (`OpponentVehicleView`). Les captures se font sur `2024_porsche_992_gt3_r`, le véhicule de référence de `tools/verify_vehicle.gd`. Le dernier prompt capture les trois voitures.
- **Hors périmètre** : piste, ciel et heure du jour ; nuit et projecteurs ; flou de mouvement plein écran ; livrées et décalcomanies (aucun asset) ; brume de chaleur ; sondes fixes le long des circuits. Le contrat Host n'est pas étendu : tout vient de `FrameView` (vitesse, `Tyres.Emissions[].Surface`, `Weather.Rain01`, `Tyres.BrakeDiscTemperatureC`, `Tyres.TemperatureC`/`Wear01`, `Damage.CrushMeters`, `WheelView.AngularSpeedRadPerSec` ; adversaires : `OpponentWheel.SpinRad`).
- **Validation** : exception explicite de l'utilisateur à `AGENTS.md` : pas de `RG_ONLY`, ni de headless, ni de `verify-quick`, même au dernier prompt. Un prompt n'est contrôlé que par la compilation et une capture sans erreur de shader. Risque accepté : une régression des scripts Godot existants (`verify_vehicle`, `verify_rain_render`, `verify_tire_deformation`) ne sera vue qu'au prochain `verify-quick` d'un autre chantier.

## Option retenue

Un shader « uber » de surface (`CarSurface.gdshader`, plus une variante double face via `.gdshaderinc`) remplace les matériaux selon leur rôle, déclaré dans le manifeste (`visual.materials`). Il porte la peinture multicouche, l'AO volumique, les salissures, la pluie et les rayures. Une extension `IVehicleVisualExtension` met ses paramètres à jour à chaque image.

Pour la peinture :
- les paillettes perturbent `NORMAL` par cellule et poussent le métal par paillette ;
- le vernis passe par `CLEARCOAT` ;
- l'effet nacré dépend de l'angle de vue ;
- une peau d'orange en bruit basse fréquence s'ajoute.

Reflets : une `ReflectionProbe` attachée à la voiture du joueur, qui exclut le calque des voitures.

Post-traitement :
- tonemap AgX ;
- FSR2 en natif (échelle 1) comme anticrénelage, repli TAA + MSAA 2× ;
- limiteur de rugosité ;
- ombres douces (taille angulaire du soleil) ;
- filtrage anisotrope 16×.

AO : un volume 3D cuit hors ligne par cartes de profondeur sur 128 directions, avec un plan de sol. Il s'accompagne d'une texture d'ombre de contact (vue de dessus floutée), projetée par un `Decal`. Le tout est stocké dans `vehicles/<id>/ao.res`.

## Options écartées

- **Retouche des `StandardMaterial3D`** (vernis + AgX seulement) : rapide, mais ni paillettes, ni état, ni AO. En dessous du niveau visé.
- **BRDF complète dans `light()`** : il faudrait réimplémenter l'éclairage de Godot (ombres, sondes, ambiance) pour un gain de paillettes marginal.
- **AO cuite dans Blender** : `ressources/` est bloqué aux agents, et les trois GLB ont des origines diverses.
- **AO par sommet dans le maillage** : il faudrait reconstruire les `ArrayMesh`, ce qui fait risquer les formes de dégâts `dmg_*`. Le volume 3D ne touche pas aux maillages et sert aussi aux adversaires.
- **Extension du contrat Host** pour les impulsions de choc : `CrushMeters` par zone suffit pour les rayures.

## Pré-mortem → parades

- Shader cassé (voiture noire ou rose) : le script de capture échoue sur `SHADER ERROR` ou `ERROR:` dans le journal Godot.
- Paillettes bruitées ou crénelées : atténuation par distance et `fwidth`, FSR2, limiteur de rugosité.
- Voiture trop sombre (AO volumique + SSAO) : `ao_strength` réglable ; le prompt 04 l'ajuste sur capture.
- Matériau en atlas (carrosserie et pneus dans un même matériau) : paillettes et vernis pondérés par le métal et la rugosité source ; l'inventaire du prompt 01 le signale.
- Sonde de réflexion coûteuse : temps GPU dans `gpu.txt` ; repli documenté (`UpdateMode.Once` relancé périodiquement).
- Vue de capture mal cadrée : caméras placées d'après l'AABB du modèle.

## Décisions

- 2026-12-02 : plan créé ; 7 prompts (6 Sonnet, 1 Haiku). Captures dans `captures/rendu-voiture/` (ignoré par git, lisible par les agents, contrairement à `artifacts/`).
