class_name LevelExit
extends Area3D

signal level_reached

@onready var portal_light: OmniLight3D = get_node_or_null("PortalLight")

var is_unlocked: bool = false


func _ready() -> void:
	body_entered.connect(_on_body_entered)
	_refresh_visual()


func set_unlocked(unlocked: bool) -> void:
	is_unlocked = unlocked
	_refresh_visual()


func _refresh_visual() -> void:
	if portal_light != null:
		portal_light.light_color = Color(0.25, 0.95, 0.55) if is_unlocked else Color(0.85, 0.25, 0.25)
		portal_light.light_energy = 3.0 if is_unlocked else 1.2


func _on_body_entered(body: Node3D) -> void:
	if is_unlocked and body.is_in_group("player"):
		level_reached.emit()
