# Contrat — référence de non-régression de FrameView

Lu par les prompts 01 à 06 et 09.

## Scénario « hôte : vue rejouée identique »

- Fichier `src/RacingGame.Physics.Headless/HoteReferenceScenarios.cs`, `Verify()`, enregistré dans `Program.cs`.
- Séquence : session du client factice (`FrontiereClientScenarios.Drive`, `SteppedHost`, délai d'image fixe 1/60 s), Sebring, deux adversaires, script `ProbeScript.Rain` (pluie), oiseaux `HostBirdDensity.Normal` ; 600 images ; un changement d'essai à l'image 300 (pour exercer `Reset`).
- Empreinte : pour chaque image et chaque champ de premier niveau de `FrameView` (ordre de déclaration), FNV-1a 64 bits des octets du champ (`MemoryMarshal` sur la vue, décalage par `Marshal.OffsetOf`, taille par `Unsafe.SizeOf` du type du champ).
- Fichier de référence : `src/RacingGame.Physics.Headless/testdata/hote-reference.txt`, une ligne par image : `<image> <champ>=<hex16> …`. Option de régénération : variable d'environnement `RG_HOTE_REFERENCE=write`, refusée si le dépôt a des modifications de `src/RacingGame.Host` non commitées par rapport à la base du plan (la référence se capture au prompt 01 seulement).
- Masque : liste fermée `Masked` en tête du fichier de scénario, chaque entrée avec sa raison ; constituée au prompt 01 en jouant deux fois la séquence et en relevant les champs qui diffèrent. Ajouter une entrée plus tard = `Bloqué (échec : …)`.
- Échec : première image et premier champ différents, valeurs attendue et obtenue.
- Intouchable après le prompt 01 : ni le fichier de référence, ni le masque, ni la séquence.

## Mesures du prompt 01

- Temps moyen et p99 de `GameHost.Tick` sur la séquence (µs, `Stopwatch.GetTimestamp`), allocations par `Tick` (attendu 0).
- Allocations de `ControlsService.RefreshSamples` (privée) : `GC.GetAllocatedBytesForCurrentThread` autour de l'appel public de `ControlsService` qui la déclenche (`ControlsService.Update`, ou celui que montre un grep de `RefreshSamples()`), relevées par image ; aucune méthode de production ajoutée pour la mesure.
