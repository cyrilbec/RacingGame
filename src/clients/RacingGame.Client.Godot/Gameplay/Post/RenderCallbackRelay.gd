extends CompositorEffect
## Relais du rappel de rendu des effets de compositeur écrits en C# (CloudShadowEffect, HeatHazeEffect, MotionBlurEffect ; plan 129).
## RenderDataRD et RenderSceneDataRD sont des objets natifs neufs à chaque image : passés à C#, la liaison leur créerait une enveloppe
## gérée par image. Le relais les lit ici et ne transmet que les tampons de scène (objet persistant) et des valeurs.

## Effet C# (RefCounted) qui expose Render(type, tampons, tampon uniforme de scène, projection, transformation de la caméra).
var target: Object


func _render_callback(callback_type: int, render_data: RenderData) -> void:
	var scene: RenderSceneData = render_data.get_render_scene_data()
	if target == null or not scene is RenderSceneDataRD:
		return
	target.Render(callback_type, render_data.get_render_scene_buffers(), scene.get_uniform_buffer(),
			scene.get_cam_projection(), scene.get_cam_transform())
