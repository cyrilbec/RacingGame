# Prompt 01 — Mesure du déterminisme entre jeux d'instructions

Modèle : Haiku, thinking low

- **Objectif et périmètre** : mesurer si les empreintes du solveur changent quand les instructions vectorielles sont désactivées. Aucun code modifié.
- **Commandes**, depuis la racine, dans trois sessions PowerShell distinctes :
  1. `$env:RG_ONLY="Empreinte du solveur"` ;
  2. puis la commande headless d'`AGENTS.md`, d'abord sans variable, ensuite avec `$env:DOTNET_EnableAVX2="0"`, enfin avec `$env:DOTNET_EnableHWIntrinsic="0"`.
- Pour chaque essai, relever « PASS » ou « FAIL » et, en cas d'échec, les entrées (véhicule, fréquence, manœuvre) dont le `sha256` diffère. Filtrer la sortie sur `FAIL|PASS|sha256`.
- **Critère de sortie** :
  - « Acquis » donne le résultat des trois essais en une ligne chacun.
  - Aucun commit de code ; un prompt sans fichier modifié est `Fait` sans commit.
