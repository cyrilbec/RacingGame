#!/usr/bin/env python
"""Controle des content/stages/<id>/site.json (contrat-site.md du plan 87)."""
import json, sys
from pathlib import Path
from zoneinfo import ZoneInfo, ZoneInfoNotFoundError

STAGES = Path(__file__).resolve().parents[2] / "content" / "stages"
FIELDS = {"schemaVersion", "latitudeDeg", "longitudeDeg", "altitudeM", "timeZone",
          "northBearingOfXDeg", "fitResidualM", "sources"}


def num(v):
    return isinstance(v, (int, float)) and not isinstance(v, bool)


# Repli quand la base IANA est absente (Windows sans paquet tzdata).
KNOWN_TZ = {"America/New_York", "America/Chicago", "America/Denver", "America/Los_Angeles",
            "Europe/Rome", "Europe/Paris", "Europe/London", "Europe/Berlin", "Europe/Madrid"}


def tz_ok(name):
    try:
        ZoneInfo(name); return True
    except ZoneInfoNotFoundError:
        return name in KNOWN_TZ and not available_tzdb()
    except Exception:
        return False


def available_tzdb():
    try:
        ZoneInfo("UTC"); return True
    except Exception:
        return False


def check(path):
    try:
        s = json.loads(path.read_text(encoding="utf-8"))
    except Exception as e:
        return [f"JSON illisible : {e}"]
    err = [f"champ absent : {k}" for k in sorted(FIELDS - s.keys())]
    if err:
        return err
    if s["schemaVersion"] != 1: err.append("schemaVersion != 1")
    for k, lo, hi in (("latitudeDeg", -90, 90), ("longitudeDeg", -180, 180),
                      ("altitudeM", -500, 9000)):
        if not num(s[k]) or not lo <= s[k] <= hi: err.append(f"{k} hors plage")
    if not num(s["northBearingOfXDeg"]) or not 0 <= s["northBearingOfXDeg"] < 360:
        err.append("northBearingOfXDeg hors [0, 360[")
    if not num(s["fitResidualM"]) or not 0 <= s["fitResidualM"] <= 15:
        err.append("fitResidualM hors [0, 15]")
    if not tz_ok(s["timeZone"]): err.append(f"fuseau inconnu : {s['timeZone']}")
    if not isinstance(s["sources"], list) or not s["sources"] or not all(isinstance(x, str) for x in s["sources"]):
        err.append("sources vide ou invalide")
    return err


def main():
    bad = 0
    for d in sorted(p for p in STAGES.iterdir() if p.is_dir()):
        site = d / "site.json"
        e = ["site.json absent"] if not site.exists() else check(site)
        for m in e: print(f"{d.name}: {m}")
        bad += bool(e)
    print("OK" if not bad else f"{bad} speciale(s) non conforme(s)")
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
