## Sonde B — végétation saisonnière et lointaine (prompt 10)

Lecture seule ; GLB lus par script Python (JSON glTF) hors dépôt. `plane_tree` et `lombardy_poplar` : GLB absents du worktree, lecture à refaire depuis `<dépôt>-ressources` (budgets supposés proches du tulipier).

| Essence | Triangles LOD0 bois / feuillage | Feuillage séparé du bois | Rameaux fins | Matériau feuillage | Nu | Automne | Floraison |
|---|---|---|---|---|---|---|---|
| tulip_poplar | 4013 / 10944 | oui (`Bark`/`Leaves`) | dans `Bark` (4 k tri), cartes de rameaux dans `Leaves` | `leaves.png` partagé par toutes les essences | masquer `Leaves` : bois seul, LOD1 725, LOD2 162 | teinte de `Leaves` (uniforme) | sans objet |
| sweetgum | 4317 / 9640 | oui | idem | idem | idem | idem | sans objet |
| hickory | 4250 / 9708 | oui | idem | idem | idem | idem | sans objet |
| slender_oak | 3344 / 5616 | oui | idem | idem | idem | idem | sans objet |
| jacaranda | 3228 / 8732 | oui | idem | idem | feuillage seul masqué | sans objet | teinte violette de `Leaves` ou cartes de fleurs (nouvelles) |
| live_oak | 6335 / 7624 (+1000 `Moss`) | oui | idem | idem | non utile (persistant) | non | pousse : seuil alpha de `Leaves` |
| plane_tree, lombardy_poplar | à lire (5 variantes) | à lire | à lire | `leaves.png` (registre) | comme tulipier | comme tulipier | sans objet |

- Bois et feuillage sont deux matériaux distincts dans chaque GLB : un état « nu » se fait par shader (seuil ou masque sur `Leaves`), sans nouveau GLB pour le LOD0/LOD1. Le bois nu est dense (3 à 4 k triangles) mais peu fourni en rameaux fins : un hiver crédible demande des rameaux ajoutés à `Bark` (travail Blender par essence).
- Imposteurs : `tools/content/blender/vegetation/impostor.py` (`bake_variant`, appelé par `build.py`, 8 vues) cuit l'atlas depuis les objets LOD, feuillage compris. Un atlas « nu » demande de relancer `bake_variant` avec `Leaves` masqué (paramètre à ajouter) : réutilisable, non sans changement. Un atlas par état et par variante, ou, pour l'automne, une teinte au shader `VegetationImpostor.gdshader` sans nouvel atlas.
- Forêts lointaines : aucune texture ni `horizon.json`. Road Atlanta et Imola placent de vrais arbres (rayon jusqu'à ~650 m, `vegetation.json`) rendus en LOD puis en imposteurs. `far_height.bin` est un champ de hauteur pour les ombres de nuages, sans lien avec la végétation. Road Atlanta : 8369 arbres (loblolly 1361, scrub 4003, caduques ~2260) ; Imola : 20487 (platane 15780). `dressing.json` ne porte que des objets (barbecue, etc.). Hors arbres, les textures du circuit (`ratl_trees`, `treeline`) sont remplacées (`replacesMaterials`). Pour automne et hiver : uniquement une teinte et un masque par essence, car aucun fond de forêt peint n'existe.
- Herbe : détectée par `MaterialClasses` (regex `grass|erba`, `ground.names` de `materials_look.json`, premier calque des multicouches) ; lames dans `GrassBlades.gdshader` (`blade_color`, ligne ~92) : point d'injection d'un facteur de verdeur global = uniforme multipliant `blade_color` ; le sol (`MAINGRASS`) passe par `StageMaterials.Grass.cs`, à teinter de même.
- Estimation corrigée : 22 variantes nues et 7 palettes surévaluent. Le feuillage étant un matériau séparé, « nu » et « automne » sont d'abord des paramètres de shader (masque, palette) : 0 GLB nouveau pour LOD0 à LOD2 si l'on accepte le bois actuel. Reste du vrai contenu : atlas d'imposteurs nus (4 essences × 3 variantes + 2 × 5 = 22 atlas, cuisson automatique), rameaux fins par essence si le rendu hiver déçoit (optionnel), cartes de fleurs du jacaranda, courbes d'herbe. Palettes d'automne : 7 acceptables comme données JSON, sans asset.
