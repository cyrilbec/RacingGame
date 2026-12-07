"""Outils de génération de matériaux Unreal par script (exécuté par UnrealEditor-Cmd, pythonscript).

Bâti sur unreal.MaterialEditingLibrary. Journal : lignes préfixées RG_MATERIAL.
"""
import unreal

MEL = unreal.MaterialEditingLibrary
DOSSIER = "/Game/Generated/Materials"


def log(message):
    unreal.log("RG_MATERIAL " + message)


def vider(material):
    """Supprime tous les nœuds. Une seule passe de delete_all_material_expressions en laisse (liste parcourue pendant qu'elle
    rétrécit) : un ancien nœud Custom, encore relié à une sortie mais privé de ses entrées, fait alors échouer les compilations."""
    restants = MEL.get_num_material_expressions(material)
    while restants:
        MEL.delete_all_material_expressions(material)
        apres = MEL.get_num_material_expressions(material)
        if apres >= restants:
            raise RuntimeError(f"nœuds impossibles à supprimer : {material.get_name()} ({apres})")
        restants = apres


def create_material(name, domain, dossier=DOSSIER):
    """Recrée <dossier>/<name> (vide l'existant) avec le domaine donné (unreal.MaterialDomain)."""
    path = f"{dossier}/{name}"
    if unreal.EditorAssetLibrary.does_asset_exist(path):
        material = unreal.EditorAssetLibrary.load_asset(path)
        vider(material)
    else:
        material = unreal.AssetToolsHelpers.get_asset_tools().create_asset(name, dossier, unreal.Material, unreal.MaterialFactoryNew())
    # Mode de mélange exigé par le domaine, posé avant lui : sinon un matériau neuf (opaque) échoue à la compilation.
    melange = {unreal.MaterialDomain.MD_DEFERRED_DECAL: unreal.BlendMode.BLEND_TRANSLUCENT,
               unreal.MaterialDomain.MD_VOLUME: unreal.BlendMode.BLEND_ADDITIVE}.get(domain)
    if melange is not None:
        material.set_editor_property("blend_mode", melange)
    material.set_editor_property("material_domain", domain)
    if domain == unreal.MaterialDomain.MD_VOLUME:
        material.set_editor_property("used_with_volumetric_cloud", True)  # sans ce drapeau, les shaders de nuages ne sont pas compiles (repli sur le materiau par defaut)
    return material


def create_function(name, dossier=DOSSIER):
    """Recrée <dossier>/<name> (MaterialFunction) : l'existant est supprimé, ses dépendants sont régénérés ensuite."""
    path = f"{dossier}/{name}"
    if unreal.EditorAssetLibrary.does_asset_exist(path):
        unreal.EditorAssetLibrary.delete_asset(path)
    return unreal.AssetToolsHelpers.get_asset_tools().create_asset(name, dossier, unreal.MaterialFunction, unreal.MaterialFunctionFactoryNew())


def function_input_type(nom):
    """Type d'entrée de fonction (unreal.FunctionInputType) : le nom exact des valeurs varie selon la version du moteur."""
    for candidat in (nom, nom.replace("FUNCTION_INPUT", "FUNCTIONINPUT")):
        if hasattr(unreal.FunctionInputType, candidat):
            return getattr(unreal.FunctionInputType, candidat)
    raise RuntimeError(f"FunctionInputType : aucune valeur {nom}")


def add(material, cls, x, y):
    if isinstance(material, unreal.MaterialFunction):
        return MEL.create_material_expression_in_function(material, cls, x, y)
    return MEL.create_material_expression(material, cls, x, y)


def connect(a, sortie, b, entree):
    if not MEL.connect_material_expressions(a, sortie, b, entree):
        raise RuntimeError(f"connexion impossible : {a.get_name()}.{sortie} -> {b.get_name()}.{entree}")


def connect_property(a, sortie, propriete):
    if not MEL.connect_material_property(a, sortie, propriete):
        raise RuntimeError(f"propriété impossible : {a.get_name()}.{sortie} -> {propriete}")


def custom(material, code, type_de_sortie, entrees, x=0, y=0, includes=()):
    """Nœud Custom. entrees : liste de (nom, expression, sortie). Les entrées sont connectées dans l'ordre."""
    node = add(material, unreal.MaterialExpressionCustom, x, y)
    node.set_editor_property("code", code)
    node.set_editor_property("output_type", type_de_sortie)
    node.set_editor_property("include_file_paths", list(includes))
    liste = []
    for nom, _, _ in entrees:
        entree = unreal.CustomInput()
        entree.set_editor_property("input_name", nom)
        liste.append(entree)
    node.set_editor_property("inputs", liste)
    for nom, expression, sortie in entrees:
        connect(expression, sortie, node, nom)
    return node


def finish(material):
    """Recompile et sauvegarde ; journal ok ou erreur."""
    nom = material.get_name()
    try:
        MEL.recompile_material(material)
        unreal.EditorAssetLibrary.save_loaded_asset(material)
        log(f"{nom} ok")
        return True
    except Exception as e:  # noqa: BLE001
        log(f"{nom} erreur : {e}")
        return False
