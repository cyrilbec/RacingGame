# Contrat — sondes du plan 86

Écrit par le prompt 01, lu par les prompts 02, 03 et 05. Chaque ligne passe de « à sonder » à `positive` ou `négative`, avec la preuve et les noms exacts trouvés.

| Sonde | Question | Positive si | Résultat |
|---|---|---|---|
| S5 tessellation | En 5.8, comment activer le déplacement Nanite (réglage de projet ou variable : `r.Nanite.Tessellation`, `r.Nanite.AllowTessellation`…), sur un matériau Substrate généré par Python (entrée `Displacement`, propriété du matériau, échelle et centre de déplacement) et sur le maillage (réglage Nanite du `StaticMesh`) ? Variable de densité de découpe (`r.Nanite.DicingRate` ou autre) et ses valeurs utiles | un plan de test de 10 m Nanite, matériau généré, déplacement visible dans une capture (luminance différente avec et sans), `gpu_ms` mesuré | à sonder |
| S6 Poly Haven | L'API publique répond-elle (`https://api.polyhaven.com/assets?t=textures`, `/files/<id>`, `/info/<id>`) ; noms des cartes (diffuse, normale DirectX, rugosité, déplacement) et résolutions disponibles | réponse JSON valide pour une texture et un modèle | à sonder |

Essais dans `artifacts/plan86-sondes/` et `/Game/Developers/Plan86/` (supprimé à la fin) ; aucun autre fichier suivi modifié.
