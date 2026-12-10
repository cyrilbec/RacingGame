# Mesures des barrières fixes

Le profil estimé du contrat est utilisé sans changement : course 1,069826 m, courbe 0 / 25 / 85 / 180 kN aux fractions 0 / 0,50 / 0,85 / 1, amortissements 45 000 et 10 000 N·s/m, récupération 0,25 s. Le montage utilise la Porsche `2024_porsche_992_gt3_r`, une sphère de châssis de rayon 0,10 m au centre de masse, en l'air au-dessus de Sebring. La couche et la butée sont synthétiques, orientées selon +X ; la géométrie réelle du manifeste est validée séparément.

| Hz | Entrée frontale (m/s) | Pic pneus / mur (m/s²) | Rebond pneus / mur (m/s) | Course max (m) |
|---:|---:|---:|---:|---:|
| 1 000 | 5 | 172 / 5 599 | 0,373 / 0,600 | 0,1312 |
| 1 000 | 35 | 1 172 / 39 196 | 3,052 / 4,200 | 0,8889 |
| 1 000 | 90 | 58 057 / 100 792 | 6,200 / 10,801 | 1,0672 |
| 2 000 | 5 | 174 / 11 199 | 0,374 / 0,600 | 0,1313 |
| 2 000 | 35 | 1 213 / 78 391 | 3,073 / 4,200 | 0,8898 |
| 2 000 | 90 | 117 584 / 201 579 | 6,214 / 10,799 | 1,0692 |

Les mêmes vitesses à 30° passent également : pic et rebond inférieurs au mur, profondeur sous la butée. La butée reste balayée par le solveur de châssis. Le cycle à masse ponctuelle de 1 000 kg vérifie à chaque pas que l'énergie cinétique plus élastique ne croît pas, sans traction, puis que la compression revient sous 10 µm en 4 s. Une jonction coplanaire produit la même trajectoire qu'un segment continu. Les contacts simultanés de deux voitures partagent l'état ; le reset et la sauvegarde sont contrôlés. Le chargeur valide le segment réel et dix corruptions avec repli atomique.

Commande déterministe : `$env:RG_ONLY='barrières pneus|architecture :|collisions :|assemblage partagé|fréquences configurées'`, puis `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles`. Résultat : 12 contrôles PASS sur 13. L'échec restant est préexistant : `RacingGameRoot.cs` contient 508 lignes au lieu de 500 au plus. Aucun seuil ni scénario existant n'a été changé. Le sélecteur `rg-only-from-diff.ps1 -Base HEAD` retourne `complet` ; la consigne d'exécution interdit la suite complète à ce prompt.

Sur Windows, Ryzen 7 5700X, SDK .NET 10.0.405, Release, les deux bancs ont été lancés séparément avec `RG_ONLY='barrières pneus : cadence chargée 1000'` puis `2000`, et la même commande avec `--bench`. Une Porsche roule sur une surface plane, accélérateur à 0,6 en première, contre un segment placé 3 m devant le départ. La dernière fenêtre après 4 s reste chargée à 0,152 m. Résultats : 1 000,0 et 2 000,0 Hz, 18,53 et 15,77 µs/pas, p99 0,1 ms, aucun abandon ni allocation, aucun AVERT ni FAIL. Ces observations ne fixent pas une capacité finale ; les essais en jeu et le calibrage restent à effectuer.
