# Prompt 07 — Inertie et vibrations

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-api.md](contrat-api.md), [contrat-forces.md](contrat-forces.md).

- Objectif : pesanteur apparente tirée de la force spécifique (freinage : eau vers le bas ; accélération : vers le haut ; virage : vers l'extérieur), charge plafonnée à 60 m/s², vibrations normales qui abaissent le seuil d'accrochage.
- Fichiers de départ : `WindscreenDrops.cs` (entrées vitre du sous-pas : remplacer `g_t = (0, −g sinθ)` par `t(L)`, ajouter `f_lp`, `a_vib`, `VibrationMps2`, remis à zéro par `Reset`) ; `WindscreenDrops.Forces.cs` (`Fs_eff = max(0, Fs − m·a_vib)`). Projection et plafond : reprendre `WindscreenWater.cs` l. 215-220.
- Ne pas modifier `WindscreenDropScenarios.cs` ni `WindscreenScenarios.cs`, ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=pare-brise simulé : inertie|pare-brise simulé : adhérence|pare-brise simulé : traînée|pare-brise simulé : budget` ; fin de prompt : headless complet.
- Critère de sortie : `inertie et vibrations` vert, les précédents toujours verts ; seul `coalescence` en échec. Essai en jeu à lister : freinage fort (eau vers le bas), virage serré (vers l'extérieur), vibreurs.
