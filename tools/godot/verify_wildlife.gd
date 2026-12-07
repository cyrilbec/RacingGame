extends SceneTree

# Verifie les oiseaux (plan 64, prompt 07) sur un jeu d'essai injecte (BirdFieldProbe : maillages simples, especes fabriquees) :
# aucun noeud sans espece, groupes par (espece, maillage, niveau), instances reparties selon Mesh et Lod publies, ombre du seul groupe
# (BirdShadowMesh, BirdShadowLod) et compilation du shader (uniformes lus par le moteur). Affiche WILDLIFE groupes=<n>.

const SHADER := "res://Wildlife/Bird.gdshader"
const SPECIES := 2
const COUNT := 40
# PresentationConstants.BirdShadowMesh / BirdShadowLod.
const SHADOW_MESH := 0
const SHADOW_LOD := 0

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var shader := load(SHADER) as Shader
	if shader == null or shader.code == "":
		fail("Bird.gdshader illisible.")
		return
	var names := []
	for uniform in shader.get_shader_uniform_list():
		names.append(uniform["name"])
	for needed in ["albedo_tex", "mode", "shoulder_half_width_m", "half_span_m", "neck_forward_m", "neck_height_m", "head_pitch_down_deg",
			"wing_flap_deg", "wing_tip_flap_deg", "wing_tip_lag_rad", "neck_blend_m", "neck_margin_m"]:
		if not names.has(needed):
			fail("Le shader ne compile pas ou n'a pas l'uniforme %s." % needed)
			return
	var probe = load("res://Wildlife/BirdFieldProbe.cs").new()
	if not probe.call("EmptyCreatesNothing"):
		fail("Une liste d'especes vide a cree un champ.")
		return
	var field: Node3D = probe.call("Build", SPECIES)
	root.add_child(field)
	if field.get_child_count() != SPECIES * 4:
		fail("%d noeuds, %d attendus (espece x maillage x niveau)." % [field.get_child_count(), SPECIES * 4])
		return
	probe.call("Present", field, COUNT, SPECIES)
	var stats: Dictionary = probe.call("Stats", field)
	# Meme repartition que BirdFieldProbe.Present : espece i % S, maillage (i / S) % 2, niveau 1 si i % 3 == 0.
	var expected := {}
	for i in COUNT:
		var key := "essai%d_%s_lod%d" % [i % SPECIES, "fly" if (i / SPECIES) % 2 == 1 else "ground", 1 if i % 3 == 0 else 0]
		expected[key] = expected.get(key, 0) + 1
	var total := 0
	for node in field.get_children():
		var multimesh := (node as MultiMeshInstance3D).multimesh
		if multimesh == null or multimesh.mesh == null:
			fail("Noeud %s sans maillage." % node.name)
			return
		if not stats.has(str(node.name)):
			fail("Noeud %s absent des statistiques." % node.name)
			return
		var visible_count: int = stats[str(node.name)]["visibles"]
		if multimesh.visible_instance_count != visible_count or visible_count != expected.get(str(node.name), 0):
			fail("%s : %d visibles, %d attendues." % [node.name, multimesh.visible_instance_count, expected.get(str(node.name), 0)])
			return
		total += visible_count
		var shadow_group := str(node.name).ends_with("_lod%d" % SHADOW_LOD) and str(node.name).contains("_ground_" if SHADOW_MESH == 0 else "_fly_")
		var casts: bool = (node as MultiMeshInstance3D).cast_shadow == GeometryInstance3D.SHADOW_CASTING_SETTING_ON
		if casts != shadow_group:
			fail("%s : ombre %s, attendue %s." % [node.name, casts, shadow_group])
			return
	if total != COUNT:
		fail("%d instances reparties, %d publiees." % [total, COUNT])
		return
	probe.call("Present", field, 0, SPECIES)
	for node in field.get_children():
		if (node as MultiMeshInstance3D).multimesh.visible_instance_count != 0:
			fail("%s garde des instances sans oiseau publie." % node.name)
			return
	print("WILDLIFE groupes=%d instances=%d" % [field.get_child_count(), total])
	print("PASS  Oiseaux : repartition par espece, maillage et niveau, ombre du seul groupe pose niveau 0, shader valide.")
	quit(0)

func fail(message: String) -> void:
	push_error(message)
	print("FAIL  " + message)
	quit(1)
