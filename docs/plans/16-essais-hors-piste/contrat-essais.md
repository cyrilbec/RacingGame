# Contrat — essais en jeu

## Départs d'essai (prompt 01)

Fichier `src/RacingGame.Client/stages/<circuit>/test-spawns.json`, facultatif, avec son schéma `test-spawns.schema.json` à côté :

```json
{
  "spawns": [
    { "id": "bac-gravier-1", "station": 1234.5, "offset": 0.0,
      "target": "Gravel", "description": "Ligne droite de 250 m, bac de gravier à l'extérieur du virage suivant." }
  ]
}
```

- `id` : minuscules, chiffres et tirets, unique. `station` (m, sur `route.json`) et `offset` (m, + à gauche, ISO 8855) placent la voiture à l'arrêt sur l'asphalte, dans le sens de la route ; la hauteur et l'assiette viennent du calcul de départ habituel (`StageSetup.GetSpawn`).
- `target` : `SurfaceType` visé (`Grass`, `Gravel`, `Sand`, `Dirt`, `Curb`).
- Lancement : `godot --path src/RacingGame.Client -- --test-spawn <id>` (véhicule et circuit par défaut ou du menu). La touche « Recommencer » ramène au même départ. Un `id` inconnu : message dans le menu et le journal, aucun changement de scène.

## Enregistrement des sessions (prompt 02)

- Chaque tentative conduite (hors rejeu) est enregistrée au format `.rgreplay` existant (`ReplayRecorder`, `docs/replay.md`) dans `user://replays/`, nommée `<aaaammjj-hhmmss>-<véhicule>-<circuit>[-<id de départ>].rgreplay`.
- Écriture à la fin de la tentative : « Recommencer », retour au menu ou fermeture. Tentative de moins de 2 s : ignorée. Les 30 plus récentes sont gardées.
- Écriture hors du fil physique. Une erreur d'écriture est signalée dans le HUD et le journal, sans interrompre la conduite.

## Rapport hors piste (prompt 03)

`dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles src/RacingGame.Client/vehicles --stages src/RacingGame.Client/stages --offtrack-report <fichier.rgreplay>`

Re-simule le replay. Une sortie commence quand une roue touche un sol hors piste (`Grass`, `Gravel`, `Sand`, `Dirt`) pendant plus de 0,2 s, et finit au retour des quatre roues sur l'asphalte ou au vibreur, ou à l'arrêt (< 1 m/s). Une ligne par sortie, séparateur `;` :

`debut_s;surfaces;vitesse_entree_kmh;distance_m;arret;decel_moy_g;decel_max_g;enfoncement_max_m;poussee_sol_max_N;couple_volant_max_Nm;contamination_max;debris_deposes`

- `surfaces` : surfaces touchées, dans l'ordre, séparées par `+`. `arret` : `oui` ou `non`. `debris_deposes` : somme des quantités déposées sur la grille pendant la sortie et les 500 m suivants.
- Puis une ligne par passage sur vibreur de plus de 0,3 s : `vibreur;debut_s;vitesse_kmh;couple_volant_crete_Nm;g_lateral_max`.
- Option `--csv <chemin>` : même contenu, écrit dans `artifacts/essais-hors-piste/`. Replay refusé ou incompatible : message et code de retour non nul.
