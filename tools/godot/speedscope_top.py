"""Résumé d'une trace Speedscope de dotnet-trace (perf-ablation.ps1 -Trace) : n'affiche que des résultats, jamais le fichier.

Usage : python tools/godot/speedscope_top.py <fichier.speedscope.json> [--thread <fragment>] [--top 25] [--from s] [--to s]

Par fil : durée couverte et part des échantillons avec du code managé. Pour le fil retenu (par défaut celui qui exécute
RacingGameRoot._Process, donc le fil principal de Godot) : chronologie par seconde (temps managé), puis fonctions les plus coûteuses
en temps inclusif et en temps propre, en ms par seconde de trace. --from/--to restreignent la fenêtre (secondes depuis le début).
"""
import argparse
import collections
import json
import sys


def intervals(profile):
    """(début, fin, pile de cadres) de chaque tranche où la pile est constante."""
    if profile.get("type") == "sampled":
        at = profile.get("startValue", 0)
        for stack, weight in zip(profile["samples"], profile["weights"]):
            yield at, at + weight, tuple(stack)
            at += weight
        return
    stack, last = [], None
    for event in profile["events"]:
        if last is not None and event["at"] > last:
            yield last, event["at"], tuple(stack)
        last = event["at"]
        if event["type"] == "O":
            stack.append(event["frame"])
        elif stack:
            # Fermeture : retire la dernière occurrence du cadre fermé.
            idx = len(stack) - 1 - stack[::-1].index(event["frame"]) if event["frame"] in stack else len(stack) - 1
            del stack[idx]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("file")
    parser.add_argument("--thread", default="")
    parser.add_argument("--top", type=int, default=25)
    parser.add_argument("--from", dest="start", type=float, default=None)
    parser.add_argument("--to", dest="end", type=float, default=None)
    args = parser.parse_args()
    with open(args.file, encoding="utf-8") as handle:
        data = json.load(handle)
    names = [frame["name"] for frame in data["shared"]["frames"]]
    unit = 1.0 if data["profiles"][0].get("unit", "milliseconds") == "milliseconds" else 1000.0
    origin = min(p.get("startValue", 0) for p in data["profiles"])
    marker = args.thread or "RacingGameRoot._Process"

    chosen = None
    print("FILS  nom                                   durée s  managé %")
    for profile in data["profiles"]:
        total = managed = 0.0
        has_marker = False
        for begin, end, stack in intervals(profile):
            total += end - begin
            if stack and not all(names[f].startswith("UNMANAGED") for f in stack):
                managed += end - begin
            if not has_marker and any(marker in names[f] for f in stack):
                has_marker = True
        if total > 0:
            print("FILS  %-38s %7.1f  %7.1f%s" % (profile["name"][:38], total / 1000.0 / unit, 100.0 * managed / total,
                                                  "  <- retenu" if has_marker and chosen is None else ""))
        if has_marker and chosen is None:
            chosen = profile
    if chosen is None:
        sys.exit("Aucun fil ne contient « %s »." % marker)

    inclusive = collections.Counter()
    exclusive = collections.Counter()
    timeline = collections.Counter()
    covered = 0.0
    for begin, end, stack in intervals(chosen):
        t0, t1 = (begin - origin) / 1000.0 / unit, (end - origin) / 1000.0 / unit
        if args.start is not None and t1 < args.start or args.end is not None and t0 > args.end:
            continue
        span = end - begin
        covered += span
        managed = [names[f] for f in stack if not names[f].startswith("UNMANAGED")]
        if managed:
            timeline[int(t0)] += span
        for name in set(names[f] for f in stack):
            inclusive[name] += span
        exclusive[names[stack[-1]] if stack else "(pile vide)"] += span
    seconds = covered / 1000.0 / unit
    print("TEMPS seconde : ms managées du fil retenu")
    print("TEMPS " + "  ".join("%d:%d" % (s, round(timeline[s] / unit)) for s in sorted(timeline)))
    print("INCL  ms/s   %  fonction (temps inclusif)")
    for name, span in inclusive.most_common(args.top):
        print("INCL  %5.0f %5.1f  %s" % (span / unit / seconds, 100.0 * span / covered, name[:150]))
    print("PROP  ms/s   %  fonction (temps propre)")
    for name, span in exclusive.most_common(args.top):
        print("PROP  %5.0f %5.1f  %s" % (span / unit / seconds, 100.0 * span / covered, name[:150]))


if __name__ == "__main__":
    main()
