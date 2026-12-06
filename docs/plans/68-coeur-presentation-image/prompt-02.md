# Prompt 02 — Scénarios d'équivalence (en échec)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-vues.md](contrat-vues.md), [contrat-cas.md](contrat-cas.md).

- Objectif : écrire les six scénarios qui fixent le résultat de chaque publieur, avant leur code. Nouveau fichier `src/RacingGame.Physics.Headless/FrontierePresentationScenarios.cs`, enregistrés dans `Program.cs` près des autres « frontière : équivalence » (~393-411, `Run("libellé", Méthode)`) :
  - « frontière : équivalence surface » ; « frontière : équivalence HUD » ; « frontière : équivalence écrans » ; « frontière : équivalence météo de présentation » ; « frontière : équivalence émissions » ; « frontière : équivalence caméras ».
- Chaque scénario construit un `FrameContext` et une `FrameView` d'entrée synthétiques (au moins 5 cas par domaine, dont les bornes : vitesse nulle, pluie 0 et 1, températures sous et au-dessus des fenêtres, écart nul, neutre, marche arrière, rejeu terminé), appelle le publieur et compare chaque champ de sortie à une valeur écrite en dur (texte exact, couleur à 1 unité près, flottants à 1e-4 relatif).
- Valeurs attendues : les calculer en lisant le code Godot (et Unreal pour les caméras de rejeu) cité dans `contrat-cas.md`, jamais avec le code testé. Origine en commentaire à côté de chaque valeur.
- Scénarios d'itération : `RG_ONLY=frontière : équivalence` : les six nouveaux échouent (publieurs vides), les anciens restent verts.
- Critère de sortie : build vert ; six scénarios en échec sur une comparaison de valeur, aucun sur une exception de montage.
