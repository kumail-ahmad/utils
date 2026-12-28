class_name CheckpointPad
extends Area3D

@export var respawn_offset: Vector3 = Vector3(0.0, 1.0, 0.0)
@onready var indicator_light: OmniLight3D = get_node_or_null("Light")

var _activated: bool = false


func _ready() -> void:
	body_entered.connect(_on_body_entered)


func _on_body_entered(body: Node3D) -> void:
	if not body.is_in_group("player"):
		return
	if body.has_method("set_spawn_point"):
		body.set_spawn_point(global_position + respawn_offset)
	if not _activated:
		_activated = true
		if indicator_light != null:
			indicator_light.light_color = Color(0.25, 1.0, 0.55)
			indicator_light.light_energy = 2.5
