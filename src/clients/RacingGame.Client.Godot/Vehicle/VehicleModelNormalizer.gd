extends Node3D
## Uniformly scales the imported vehicle asset to its documented overall length,
## then centers its horizontal bounds and places its lowest point on the floor.

@export_node_path("Node3D") var asset_path: NodePath = ^"Asset"
## Dimensions in meters, ordered as width (X), height (Y), length (Z).
@export var target_dimensions_meters: Vector3 = Vector3.ZERO
@export_range(0.0, 0.5, 0.01) var proportion_warning_tolerance: float = 0.05
## Match wheel groups under Asset to identically named pivots under the package root.
@export var attach_imported_wheels: bool = false

## Optional steering-wheel group, as a path from the package root (e.g. Asset/COCKPIT/STEER). It moves under the `SteeringWheel` pivot, whose +Z
## points from the hub to the driver. The pivot is re-centered on the group's bounds in the plane
## perpendicular to that axis, so the wheel can turn around its hub.
@export var steering_wheel_group_path: NodePath = NodePath()

const WHEEL_NAMES := [&"WheelFrontLeft", &"WheelFrontRight", &"WheelRearLeft", &"WheelRearRight"]


func _ready() -> void:
	var asset := get_node_or_null(asset_path) as Node3D
	if asset == null:
		push_error("VehicleModelNormalizer: asset_path must point to the imported GLB Node3D.")
		return
	if (
		not target_dimensions_meters.is_finite()
		or target_dimensions_meters.x <= 0.0
		or target_dimensions_meters.y <= 0.0
		or target_dimensions_meters.z <= 0.0
	):
		push_error("VehicleModelNormalizer: target_dimensions_meters must contain positive dimensions in meters.")
		return

	# Bounds are measured in the package root's local coordinate system. Reset the
	# instance transform first so the calibration can be repeated without compounding.
	asset.transform = Transform3D.IDENTITY
	var root_inverse := global_transform.affine_inverse()
	var mesh_nodes: Array[MeshInstance3D] = []
	_collect_meshes(asset, mesh_nodes)
	if mesh_nodes.is_empty():
		push_error("VehicleModelNormalizer: the imported GLB contains no MeshInstance3D nodes.")
		return

	var bounds := AABB()
	var has_bounds := false
	for mesh_node in mesh_nodes:
		if mesh_node.mesh == null:
			continue
		var mesh_to_root := root_inverse * mesh_node.global_transform
		var mesh_bounds: AABB = mesh_to_root * mesh_node.mesh.get_aabb()
		if has_bounds:
			bounds = bounds.merge(mesh_bounds)
		else:
			bounds = mesh_bounds
			has_bounds = true
	if not has_bounds or bounds.size.z <= 0.001:
		push_error("VehicleModelNormalizer: could not measure a positive vehicle length on the -Z/+Z axis.")
		return

	# Keep the GLB proportions: the documented overall length is the calibration reference.
	var factor := target_dimensions_meters.z / bounds.size.z
	asset.scale = Vector3.ONE * factor
	var center := bounds.position + bounds.size * 0.5
	asset.position = Vector3(-center.x * factor, -bounds.position.y * factor, -center.z * factor)

	if attach_imported_wheels:
		_attach_wheels(asset)

	if not steering_wheel_group_path.is_empty():
		_attach_steering_wheel()

	var scaled_size := bounds.size * factor
	for axis in range(2):
		var target := target_dimensions_meters[axis]
		if absf(scaled_size[axis] - target) / target > proportion_warning_tolerance:
			var warning := "VehicleModelNormalizer: imported proportions differ from documented dimensions; "
			warning += "scaled size is %s m, target is %s m." % [scaled_size, target_dimensions_meters]
			push_warning(warning)
			break


func _attach_wheels(asset: Node3D) -> void:
	# Resolve every group before modifying the scene, and keep the calibrated
	# wheel scale when moving the geometry out of the chassis hierarchy.
	var groups: Array[Node3D] = []
	var pivots: Array[Node3D] = []
	for wheel_name in WHEEL_NAMES:
		var path := NodePath(wheel_name)
		var group := asset.get_node_or_null(path) as Node3D
		var pivot := get_node_or_null(path) as Node3D
		if group == null or pivot == null:
			push_error("VehicleModelNormalizer: missing wheel group or pivot: %s." % wheel_name)
			return
		groups.append(group)
		pivots.append(pivot)

	for i in range(groups.size()):
		var group := groups[i]
		var pivot := pivots[i]
		pivot.position = to_local(group.global_position)
		group.reparent(pivot, true)


func _attach_steering_wheel() -> void:
	var group := get_node_or_null(steering_wheel_group_path) as Node3D
	var pivot := get_node_or_null(^"SteeringWheel") as Node3D
	if group == null or pivot == null:
		push_error("VehicleModelNormalizer: missing steering wheel group or SteeringWheel pivot.")
		return
	var meshes: Array[MeshInstance3D] = []
	_collect_meshes(group, meshes)
	var frame := Transform3D(pivot.global_transform.basis.orthonormalized(), Vector3.ZERO)
	var frame_inverse := frame.affine_inverse()
	var bounds := AABB()
	var has_bounds := false
	for mesh_node in meshes:
		if mesh_node.mesh == null:
			continue
		var mesh_bounds: AABB = (frame_inverse * mesh_node.global_transform) * mesh_node.mesh.get_aabb()
		bounds = mesh_bounds if not has_bounds else bounds.merge(mesh_bounds)
		has_bounds = true
	if not has_bounds:
		push_error("VehicleModelNormalizer: the steering wheel group contains no mesh.")
		return
	var center := bounds.position + bounds.size * 0.5
	var along_axis := (frame_inverse * pivot.global_position).z
	pivot.global_position = frame * Vector3(center.x, center.y, along_axis)
	group.reparent(pivot, true)


func _collect_meshes(node: Node, result: Array[MeshInstance3D]) -> void:
	if node is MeshInstance3D:
		result.append(node as MeshInstance3D)
	for child in node.get_children():
		_collect_meshes(child, result)
