# Prompt 09 — Option « Oiseaux » du launcher

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-frontiere.md](contrat-frontiere.md).

- Objectif : `HostSettings.Wildlife` (persisté, défaut `Normal`) et `OptionEntry` `wildlife.birds` (section « Option »), reprise dans la requête de session ; le launcher l'affiche par son catalogue, sans règle propre.
- Fichiers de départ : `Host/Options/OptionCatalog.Weather.cs` (modèle complet), `Host/Options/OptionCatalog.cs` (appel des `Build…`), `Host/HostSettings*.cs` (magasin `Weather`).
- Scénario : dans le fichier des scénarios d'options le plus proche, « options : oiseaux » (défaut, persistance, trois choix, requête).
- Contrôles : `RG_ONLY=options|frontière|architecture`.
- Critère de sortie : verts.
