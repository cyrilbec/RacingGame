# Contrat — sondes Unreal

Écrit par le prompt 01, lu par les prompts 02, 03, 05 et 08. Chaque ligne passe de « à sonder » à `positive` ou `négative`, avec la preuve (ligne de journal, valeur de variable console, `gpu_ms`) et les noms exacts trouvés.

| Sonde | Question | Positive si | Résultat |
|---|---|---|---|
| S1 reconstruction | Le plugin DLSS de la machine accepte-t-il le débruitage des rayons (DLSS-RR) avec Lumen ? Nom exact de la variable (`r.NGX.DLSS.DenoiserMode` ou autre) et valeur qui l'active | variable acceptée, journal du plugin sans refus, image capturée non noire, `gpu_ms` mesuré avec et sans | à sonder |
| S2 volumes | Niagara a-t-il un rendu de volumes hétérogènes (`NiagaraHeterogeneousVolumeRendererProperties` ou équivalent 5.8) créable par script Python sur `NS_RgParticles` (plan 81) ? Variables console nécessaires (`r.HeterogeneousVolumes`…) | un émetteur de test rendu sans erreur de compilation de matériau | à sonder |
| S3 convolution | `BloomMethod = BM_FFT` avec le noyau par défaut du moteur (chemin exact de la texture) fonctionne-t-il en DX12 SM6 ? | capture sans erreur, `gpu_ms` mesuré | à sonder |
| S4 lumière des reflets | `LumenRayLightingMode = HitLighting` (complet) accepté en 5.8 (nom exact de l'énumération) | capture sans erreur | à sonder |

Une sonde ne modifie aucun fichier suivi hors de ce contrat (essais dans `artifacts/plan85-sondes/`, non versionné). Machine sans DLSS ou sans Unreal : la sonde concernée est `négative (indisponible : <raison>)`.
