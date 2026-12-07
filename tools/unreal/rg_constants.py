"""Constantes de présentation du contrat d'hôte (rg_host.h, miroirs de PresentationConstants) lues par les scripts Unreal : une seule source,
jamais recopiées ici. host_constant("RG_PERSON_SWAY_SPEED") rend la valeur numérique de la macro."""
import os
import re

HEADER = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "src", "RacingGame.Host.Native", "include", "rg_host.h")

_values = None


def host_constant(name):
    global _values
    if _values is None:
        with open(HEADER, encoding="utf-8") as header:
            _values = {m.group(1): float(m.group(2)) for m in re.finditer(r"^#define\s+(RG_\w+)\s+\(?(-?\d+(?:\.\d+)?)\)?", header.read(), re.MULTILINE)}
    return _values[name]
