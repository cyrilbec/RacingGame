# Contexte — plan 80 « materiaux-generiques »

Jamais lu par un prompt.

## Fiche de cadrage

- Symptôme : 18 clés de `materials_look.json` publiées par la description de spéciale (plan 74) ne sont appliquées que par Godot ; Unreal les journalise (`NON_APPLIQUES`, `tools/unreal/rg_ground_import.py:31-50`) et le scénario les tolère (`UnrealNotRead`, étiquettes `[moteur]`). Chaque clé décrit un effet de Godot (« coulures du shader de famille », « jets de fontaine ») plutôt qu'une donnée du circuit : chaque nouveau circuit ou effet ajoute une clé à recoder dans chaque client.
- Réussi si : la description publie un vocabulaire générique fermé (énumérations du contrat) ; Godot et l'import Unreal traitent chaque type, sinon le build échoue ; `UnrealNotRead` et `NON_APPLIQUES` n'existent plus ; les 5 spéciales gardent sous Godot leur aspect actuel. Essai en jeu : les 5 spéciales sous Godot et Unreal, éléments listés au prompt 08.
- Priorité : généralité du vocabulaire > fidélité au pixel de Godot sous Unreal (équivalent visuel jugé à l'œil par l'utilisateur).
- Hors périmètre : shaders communs aux deux moteurs ; nouveaux effets.

## Décisions

- Utilisateur (6 décembre 2026) : pas d'exception ; les deux clients ont besoin de ces données ; les clés actuelles sont trop spécifiques.
- Propriétés que glTF sait nommer (mode alpha, seuil, rugosité, spéculaire, double face, lumière ponctuelle) : gardées dans la description sous les noms et la sémantique de glTF (`alphaMode`, `alphaCutoff`, `roughnessFactor`, `KHR_materials_specular`, `doubleSided`, `KHR_lights_punctual`), sans réécrire les `.glb` (fichiers binaires volumineux, 5 spéciales, import Assetto Corsa à refaire sinon). Écart assumé à la proposition « écrire dans le glTF » : même vocabulaire, réversible.
- Effets sans équivalent glTF : blocs génériques à paramètres (calque de surface, aspect du sol herbeux, eau, comportement de nœud, émetteur, lumière) ; énumérations fermées dans le contrat.
- Garde-fou : Godot `switch` exhaustif (CS8509 en erreur par `TreatWarningsAsErrors`) ; Unreal (import Python) table `HANDLERS` comparée au vocabulaire généré, contrôlée par `tools/unreal/check-boundary.ps1` au build et à l'ouverture de l'import.
- Version : `RG_API_VERSION` 20 (schéma de description changé), au prompt 02.

## Pré-mortem

- Aspect Godot dégradé par la migration (personne ne lance Godot pendant la campagne) → scénario d'équivalence : chaque valeur d'origine retrouvée dans la nouvelle description pour les 5 spéciales.
- Unreal « traite » un type par un gestionnaire vide → le scénario vérifie que chaque gestionnaire modifie un paramètre de matériau ou crée un acteur (marqueur `applied` journalisé par l'import, compté par type).
- Vocabulaire qui redevient spécifique au fil des circuits → règle dans le skill `import-circuit` : un nouvel effet = un nouveau type dans le contrat, jamais une clé de spéciale.
