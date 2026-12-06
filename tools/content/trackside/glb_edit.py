"""Réécriture réversible d'un GLB de circuit (contrat-glb.md) : retrait de triangles, ajout de primitives.

Tout est annulable : `asset.extras.trackside` garde de quoi remettre le glTF d'origine ; l'application part toujours de l'état
d'origine (roadUvBake puis trackside annulés en mémoire), donc deux applications donnent les mêmes octets.
Les accesseurs et vues ajoutés s'écrivent à la fin du BIN ; les données d'origine ne bougent pas.
"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "road_uv"))
import bake_road_uv as bru  # noqa: E402

KEY = "trackside"


def restore(gltf, extras):
    """Remet le glTF d'avant l'application (primitives, indices, accesseurs, vues, taille du tampon)."""
    meshes = gltf["meshes"]
    for mesh_key, count in extras["added"].items():
        del meshes[int(mesh_key)]["primitives"][-count:]
    for record in sorted(extras["removed"], key=lambda r: (r["mesh"], r["position"])):
        meshes[record["mesh"]]["primitives"].insert(record["position"], record["primitive"])
    for record in extras.get("detached", []):
        node = gltf["nodes"][record["node"]]
        items = list(node.items())
        items.insert(record["position"], ("mesh", record["mesh"]))
        node.clear()
        node.update(items)  # ordre des clés d'origine : mêmes octets après restauration
    for record in extras["modified"]:
        primitive = meshes[record["mesh"]]["primitives"][record["prim"]]
        if record["indices"] is None:
            primitive.pop("indices", None)
        else:
            primitive["indices"] = record["indices"]
    del gltf["accessors"][extras["accessors"]:]
    del gltf["bufferViews"][extras["bufferViews"]:]
    gltf["buffers"][0]["byteLength"] = extras["bufferByteLength"]
    del gltf["asset"]["extras"][KEY]
    if not gltf["asset"]["extras"]:
        del gltf["asset"]["extras"]


def original_state(gltf):
    """Annule en mémoire roadUvBake puis trackside. Retourne la taille d'origine du BIN, ou None si rien n'était appliqué."""
    base = None
    extras = gltf.get("asset", {}).get("extras", {})
    if "roadUvBake" in extras:
        bake = extras["roadUvBake"]
        bru.restore(gltf, bake)
        base = bake["binBase"]
        gltf["buffers"][0]["byteLength"] = base
    extras = gltf.get("asset", {}).get("extras", {})
    if KEY in extras:
        base = extras[KEY]["binBase"]
        restore(gltf, extras[KEY])
    return base


class OriginalGlb:
    """GLB ouvert en lecture, JSON ramené à l'état d'origine (accesseurs de lecture : bru.read_accessor)."""

    def __init__(self, path):
        self.glb = bru.Glb(path)
        self.gltf = self.glb.gltf
        base = original_state(self.gltf)
        self.base = self.glb.bin_length if base is None else base

    def close(self):
        self.glb.close()


class Edits:
    """Modifications demandées par les générateurs ; appliquées d'un coup par `finish`."""

    def __init__(self, original):
        self.original = original
        self.removals = {}  # (mesh, prim) -> lignes de triangles à retirer
        self.additions = []  # (mesh, material, positions, normals, uvs, indices)

    def remove_triangles(self, mesh, prim, rows):
        rows = np.asarray(rows, dtype=np.int64)
        if len(rows):
            self.removals.setdefault((mesh, prim), []).append(rows)

    def add_primitive(self, mesh, material, positions, normals, uvs, indices):
        self.additions.append((mesh, material, np.asarray(positions, dtype=np.float32), np.asarray(normals, dtype=np.float32),
                               np.asarray(uvs, dtype=np.float32), np.asarray(indices, dtype=np.uint32)))

    def finish(self):
        """Applique au glTF ; retourne (blobs, taille ajoutée, statistiques)."""
        glb, gltf, base = self.original.glb, self.original.gltf, self.original.base
        stats = {"trianglesRemoved": 0, "trianglesAdded": 0, "primitivesAdded": 0, "primitivesEmptied": 0}
        if not self.removals and not self.additions:
            return [], 0, stats
        extras = {"version": 1, "binBase": base, "accessors": len(gltf["accessors"]), "bufferViews": len(gltf["bufferViews"]),
                  "bufferByteLength": gltf["buffers"][0]["byteLength"], "modified": [], "removed": [], "added": {}}
        writer = bru.Writer(gltf, base)

        emptied = []
        for (mesh, prim), parts in sorted(self.removals.items()):
            primitive = gltf["meshes"][mesh]["primitives"][prim]
            if primitive.get("mode", 4) != 4:
                raise ValueError("retrait de triangles : primitive %d/%d n'est pas en TRIANGLES" % (mesh, prim))
            if "indices" in primitive:
                indices = bru.read_accessor(glb, primitive["indices"])[:, 0].astype(np.int64)
            else:
                indices = np.arange(gltf["accessors"][primitive["attributes"]["POSITION"]]["count"], dtype=np.int64)
            triangles = indices.reshape(-1, 3)
            rows = np.unique(np.concatenate(parts))
            if rows[0] < 0 or rows[-1] >= len(triangles):
                raise ValueError("retrait de triangles : ligne hors primitive %d/%d" % (mesh, prim))
            keep = np.delete(triangles, rows, axis=0)
            stats["trianglesRemoved"] += len(rows)
            if len(keep) == 0:
                emptied.append((mesh, prim))
                continue
            extras["modified"].append({"mesh": mesh, "prim": prim, "indices": primitive.get("indices")})
            primitive["indices"] = writer.add(keep.reshape(-1).astype(np.uint32), "SCALAR", 5125, 34963)
        # Maillage entièrement vidé sans ajout : un glTF n'admet pas `primitives` vide, ses nœuds perdent leur maillage.
        added = {a[0] for a in self.additions}
        count = {}
        for mesh, _ in emptied:
            count[mesh] = count.get(mesh, 0) + 1
        whole = {m for m, n in count.items() if n == len(gltf["meshes"][m]["primitives"]) and m not in added}
        for index, node in enumerate(gltf.get("nodes", [])):
            if node.get("mesh") in whole:
                extras.setdefault("detached", []).append({"node": index, "position": list(node).index("mesh"), "mesh": node.pop("mesh")})
        stats["primitivesEmptied"] += sum(count[m] for m in whole)
        for mesh, prim in sorted((e for e in emptied if e[0] not in whole), reverse=True):
            primitives = gltf["meshes"][mesh]["primitives"]
            extras["removed"].append({"mesh": mesh, "position": prim, "primitive": primitives.pop(prim)})
            stats["primitivesEmptied"] += 1

        for mesh, material, positions, normals, uvs, indices in self.additions:
            attributes = {
                "POSITION": writer.add(positions, "VEC3", 5126, 34962, minmax=(positions.min(axis=0).tolist(), positions.max(axis=0).tolist())),
                "NORMAL": writer.add(normals, "VEC3", 5126, 34962),
                "TEXCOORD_0": writer.add(uvs, "VEC2", 5126, 34962)}
            primitive = {"attributes": attributes, "indices": writer.add(indices, "SCALAR", 5125, 34963), "material": material,
                         "extras": {KEY: True}}  # marque : hors du classement des matériaux de bake_road_uv
            gltf["meshes"][mesh]["primitives"].append(primitive)
            extras["added"][str(mesh)] = extras["added"].get(str(mesh), 0) + 1
            stats["trianglesAdded"] += len(indices) // 3
            stats["primitivesAdded"] += 1

        gltf.setdefault("asset", {}).setdefault("extras", {})[KEY] = extras
        gltf["buffers"][0]["byteLength"] = base + writer.size
        return writer.blobs, writer.size, stats


def apply(path, generators, log=print):
    """Applique les générateurs (fonctions `generate(original, edits)`) à l'état d'origine du GLB ; retourne les statistiques."""
    original = OriginalGlb(path)
    try:
        edits = Edits(original)
        for generate in generators:
            generate(original, edits)
        blobs, size, stats = edits.finish()
        bru.write_glb(original.glb, original.gltf, original.base, blobs, original.base + size, path + ".tmp")
    finally:
        original.close()
    os.replace(path + ".tmp", path)
    return stats


def restore_file(path):
    """Ramène le fichier à l'état d'origine (roadUvBake et trackside annulés)."""
    return apply(path, [])
