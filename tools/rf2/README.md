# Journal de télémétrie rFactor 2

`rf2_journal.py` enregistre la télémétrie de la voiture du joueur dans rFactor 2 : couple de la colonne de direction, angle du volant, accélérations, efforts et charges des quatre pneus, sortie du retour de force. Le journal sert de **référence de simulation** pour régler une voiture de RacingGame (bandes du banc de limite, cibles du retour de force). Ce n'est pas une mesure réelle : une cible qui en vient porte la confiance `estimate`, jamais `sourced`.

Windows uniquement, Python 3 sans paquet supplémentaire. Le script ne fait que lire la mémoire partagée : il n'envoie rien à rF2.

## 1. Installer le plugin de mémoire partagée

Le script lit les données publiées par le plugin « rF2 Shared Memory Map » (TheIronWolf). Si SimHub ou CrewChief est installé, le plugin l'est souvent déjà : passer au contrôle (étape 3).

1. Télécharger `rf2_sm_tools_3.7.15.1.zip` depuis la page du projet : <https://github.com/TheIronWolfModding/rF2SharedMemoryMapPlugin> (section « Download »).
2. Copier `rFactor2SharedMemoryMapPlugin64.dll` dans `<rFactor 2>\Bin64\Plugins\`.

## 2. Activer le plugin

Dans `<rFactor 2>\UserData\player\CustomPluginVariables.json`, l'entrée du plugin doit valoir :

```json
"rFactor2SharedMemoryMapPlugin64.dll": {
  " Enabled": 1,
  "UnsubscribedBuffersMask": 160
}
```

Garder les autres clés déjà présentes. Le masque des tampons coupés (UnsubscribedBuffersMask) ne doit contenir ni 1 (télémétrie), ni 2 (classements), ni 16 (retour de force) ; 160 (graphismes et météo coupés) convient. Relancer rF2 après la modification.

## 3. Contrôler avant de rouler

Lancer rF2, monter dans la voiture en piste, puis depuis la racine du dépôt :

```powershell
python -I tools/rf2/rf2_journal.py --check
```

Pendant 10 s, le script affiche la voiture, le circuit, la vitesse, l'angle du volant, le couple de colonne et les charges avant. Tourner le volant et rouler un peu : l'angle et le couple doivent bouger. La dernière ligne doit être « Disposition cohérente : prêt à enregistrer. » Sinon, ne pas enregistrer et transmettre la sortie : la version du plugin ne correspond pas à la disposition attendue (3.7.15.x).

## 4. Enregistrer

```powershell
python -I tools/rf2/rf2_journal.py --note "IR18 road, Sebring, réglage par défaut, FFB mult 1.0"
```

Le script attend rF2 s'il n'est pas lancé, n'enregistre que lorsque tu es dans la voiture (pas dans les menus) et s'arrête par Ctrl+C (ou `--duree <secondes>`). Les fichiers vont dans `artifacts/rf2-journal/<horodatage>/` (`--sortie` pour un autre dossier).

Conditions :

- **Voiture** : Dallara IR18, configuration circuit routier, réglage par défaut, pneus primaires, demi-plein.
- **Circuit** : un circuit présent aussi dans RacingGame si tu l'as dans rF2 (Sebring, Imola, Long Beach, Road Atlanta ou Daytona), sinon un circuit routier sec quelconque. Session d'essai seul, piste sèche, sans IA.
- **Note** : circuit, réglage, et tes réglages de retour de force rF2 (multiplicateur de la voiture, lissage). Le couple de colonne n'en dépend pas, la valeur de sortie oui.

Manœuvres, dans l'ordre, une dizaine de minutes en tout :

1. Trois tours à rythme normal.
2. Un virage rapide à rayon constant pris trois fois en augmentant la vitesse à chaque passage, jusqu'au sous-virage.
3. Un virage lent poussé jusqu'au sous-virage, puis un autre en remettant franchement les gaz jusqu'à ce que l'arrière glisse.
4. Deux freinages appuyés en ligne droite depuis la vitesse de pointe, dont un jusqu'au blocage des roues avant.
5. Un passage sur un vibreur à vitesse moyenne.

## Contenu du journal

| Fichier | Contenu |
| --- | --- |
| `telemetrie.csv` | Une ligne par mise à jour de la télémétrie (50 Hz côté plugin) : temps, position, vitesses et accélérations locales, entrées, angle du volant (`volant_brut` × rotation / 2), couple de colonne (`couple_colonne_nm`), hauteurs, appuis, puis par roue (`av_g`, `av_d`, `ar_g`, `ar_d`) charge, efforts, vitesses à l'empreinte et au sol, carrossage, pincement, glisse, débattement, pression et températures. |
| `ffb.csv` | Valeur de sortie du retour de force de rF2 (`valeur_ffb`, après ses réglages ; 400 Hz côté plugin), une ligne à chaque changement. |
| session.json | Voiture, circuit, rotation du volant, montes, note, tailles de structures, cadences et maxima mesurés, alertes. |

Les deux CSV partagent l'horloge `t_s`. Les valeurs sont brutes, dans le repère de rF2 : x vers la gauche, y vers le haut, z vers l'arrière ; volant de -1 (gauche) à 1 (droite). Le signe du couple de colonne se déduit des données (corrélation avec l'accélération latérale). La télémétrie à 50 Hz suffit pour les courbes établies (couple selon l'accélération latérale, chute à la limite, angle de volant) ; les transitoires rapides ne s'en déduisent que par `ffb.csv`.

Disposition mémoire reprise de `Include/rF2State.h` du plugin (alignement 4 octets, chaque tampon précédé de deux compteurs de version). La fin de la structure de télémétrie (batterie, moteur électrique) diffère entre versions du plugin ; elle est lue comme un bloc opaque de même taille, et le contrôle de vraisemblance porte sur les roues, situées après.
