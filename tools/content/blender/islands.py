"""Utilitaires Blender : îlots de triangles (sommets de même position regroupés) et séparation par îlots.

Module importé par les scripts de `tools/content/blender/` ; exécuté dans Blender (`bpy`).
"""
import bmesh
import bpy


def face_islands(mesh, digits=5):
    """Étiquette d'îlot de chaque triangle ; les sommets de même position (arrondie) sont fusionnés."""
    pos = {}
    parent = []

    def find(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    vkey = []
    for v in mesh.vertices:
        key = (round(v.co.x, digits), round(v.co.y, digits), round(v.co.z, digits))
        if key not in pos:
            pos[key] = len(parent)
            parent.append(len(parent))
        vkey.append(pos[key])
    for p in mesh.polygons:
        ids = [vkey[i] for i in p.vertices]
        root = find(ids[0])
        for other in ids[1:]:
            r2 = find(other)
            if r2 != root:
                parent[r2] = root
    labels = {}
    out = []
    for p in mesh.polygons:
        r = find(vkey[p.vertices[0]])
        out.append(labels.setdefault(r, len(labels)))
    return out, len(labels)


def island_stats(obj, labels_n=None):
    """Liste [(étiquette, nb de triangles, min, max)] des îlots d'un objet (coordonnées monde)."""
    mesh = obj.data
    labels, n = labels_n or face_islands(mesh)
    mw = obj.matrix_world
    lo = [[1e9] * 3 for _ in range(n)]
    hi = [[-1e9] * 3 for _ in range(n)]
    cnt = [0] * n
    for p, lab in zip(mesh.polygons, labels):
        cnt[lab] += 1
        for vi in p.vertices:
            c = mw @ mesh.vertices[vi].co
            for k in range(3):
                lo[lab][k] = min(lo[lab][k], c[k])
                hi[lab][k] = max(hi[lab][k], c[k])
    return [(i, cnt[i], lo[i], hi[i]) for i in range(n)]


def split_faces(obj, groups, name_of):
    """Sépare `obj` en un objet par clé de `groups` (liste, par triangle, d'une clé ou None = reste).

    Crée les objets `name_of(key)` (copies conservant matériaux, UV, normales) ; l'objet d'origine garde les
    triangles de clé None. Retourne {clé: objet}.
    """
    out = {}
    keys = sorted({g for g in groups if g is not None}, key=str)
    for key in keys:
        new = obj.copy()
        new.data = obj.data.copy()
        new.name = name_of(key)
        new.data.name = new.name
        for c in list(new.users_collection):
            c.objects.unlink(new)
        for c in obj.users_collection:
            c.objects.link(new)
        bm = bmesh.new()
        bm.from_mesh(new.data)
        bm.faces.ensure_lookup_table()
        kill = [f for f, g in zip(bm.faces, groups) if g != key]
        bmesh.ops.delete(bm, geom=kill, context='FACES')
        loose = [v for v in bm.verts if not v.link_faces]
        bmesh.ops.delete(bm, geom=loose, context='VERTS')
        bm.to_mesh(new.data)
        bm.free()
        out[key] = new
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.faces.ensure_lookup_table()
    kill = [f for f, g in zip(bm.faces, groups) if g is not None]
    bmesh.ops.delete(bm, geom=kill, context='FACES')
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context='VERTS')
    bm.to_mesh(obj.data)
    bm.free()
    return out
