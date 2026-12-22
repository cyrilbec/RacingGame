# Chantier « clients-nettoyage » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Origine

Étude `docs/plans/archives/clients-affichage-seuls.html` (6 décembre 2026), solution D retenue. Dernier lot : verrouiller par des contrôles ce que les plans 68 à 71 ont obtenu, unifier les publieurs, documenter le contrat d'adaptateur pour un troisième moteur.

## Fiche de cadrage

- Symptôme : rien n'empêche aujourd'hui une règle de revenir dans un client. Les contrôles de frontière ne lisent que le client Godot ; Unreal et l'import Python ne sont pas contrôlés ; la parité Unreal n'est mesurée par aucun scénario ; les publieurs de l'hôte ont des signatures disparates ; l'historique des versions d'API est éparpillé (README de l'hôte et `portage-moteur.md` en retard : « version 12 »).
- Réussi si : « frontière : client Unreal sans règle » et « frontière : champs consommés (Unreal) » passent et échoueraient sur le code d'avant le plan 70 ; tous les publieurs passent par `IFramePublisher` ; `docs/portage-moteur.md` donne la liste exacte de ce qu'un troisième moteur applique et instancie ; l'étude est versionnée sous `docs/plans/etudes/`.
- Priorité : contrôles fiables (pas de faux positifs), puis documentation, puis la durée.
- Hors périmètre : nouvelles fonctions, nouveaux champs.

## Faits établis

- `tools/check_plans.py` ~271 ne saute que `archives` et `_modele` : un dossier `docs/plans/etudes/` y est pris pour un plan et fait échouer le contrôle. L'étude n'a donc pas pu être versionnée le 6 décembre 2026 ; une copie non suivie est dans l'arbre principal.
- Contrôles de frontière existants : `FrontiereClientScenarios.cs` (« client image seule », « accès directs », `VerifyFields` ~276 pour « champs consommés », côté Godot seulement).

## Décisions

- Les jetons interdits côté Unreal sont des noms de symboles supprimés par les plans 69 et 70, pas des constantes numériques (trop de faux positifs).
- La parité se mesure par les champs : un champ feuille de `FrameView` non lu par Unreal doit figurer dans une table d'exceptions avec sa raison.
