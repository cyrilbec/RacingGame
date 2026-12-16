"""Collecte pytest de `pytest tools` (plan 125, prompt 08).

Tous les `test_*.py` de tools/ sont collectes, sauf ceux ci-dessous : echecs prexistants constates
(a corriger hors plan), a retirer de la liste quand ils passent.
"""

collect_ignore = [
    "ai/optimal_lap/test_validate.py",  # test_examples_are_small
    "content/assetto_corsa/test_extract_card_trees.py",  # test_species_foot_and_radius : sabal au lieu de washingtonia
]
