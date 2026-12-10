# Essai en jeu dans Godot à Sebring

Utiliser la Porsche 992 GT3 R sur piste sèche et retrouver les témoins par leur abscisse le long du parcours. Les vitesses sont des cibles au contact. Pour le panneau, l’angle, le point de contact et la géométrie du véhicule influencent le verdict. Ajuster la vitesse et consigner le premier essai de chaque côté du seuil.

| Zone | Manœuvre | Résultat attendu |
|---|---|---|
| 4 048 m, mur témoin | Arriver face au mur à environ 18 km/h puis à 126 km/h. | Réponse rigide et visible comme référence. |
| 5 418 m, segment de 175 pneus | Reprendre les deux vitesses de face, puis viser environ 30° d’obliquité à 126 km/h. | Compression vers l’arrière, décélération plus progressive qu’au mur, retour à la forme initiale et maintien de la butée. Aucun morceau de décor fixe superposé dans la région découpée. |
| 490 m, plot | Toucher le plot de biais à faible vitesse. Attendre son arrêt puis le toucher à nouveau. | Le plot se déplace, se stabilise et repart au second choc. |
| 590 m, panneau 300 | Approcher de face vers 6 km/h puis, depuis une tentative redémarrée, vers 10 km/h. | À confirmer sur place. Sous le seuil de 800 N en moyenne sur 20 ms, le panneau bouge entier. Au seuil ou au-dessus, la plaque et les deux montants se séparent. |
| Après la rupture | Redémarrer la tentative. | Le panneau et le plot reprennent leur pose initiale et les pneus retrouvent leur forme au repos. |

En cas d’objet absent, mal identifié ou dessiné en double, relever l’abscisse, le côté de la piste et une capture. Les corrections persistantes se font dans [le lot de Sebring](../../../tools/content/trackside/lots/sebring_physics.json) puis le manifeste se régénère selon [le contrat](contrat-realisations.md#inventaire-et-corrections-persistantes).
