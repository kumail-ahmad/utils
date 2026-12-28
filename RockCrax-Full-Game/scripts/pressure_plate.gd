class_name PressurePlate
extends Area3D

signal triggered

@export var target_nodes: Array[NodePath] = []
@export var one_shot: bool = true
@export var press_depth: float = 0.12

@onready var plate_mesh: Node3D = get_node_or_null("PlateMesh")

var _is_pressed: bool = false
var _start_y: float = 0.0


func _ready() -> void:
	if plate_mesh != null:
		_start_y = plate_mesh.position.y
	body_entered.connect(_on_body_entered)


func _on_body_entered(body: Node3D) -> void:
	if not body.is_in_group("player"):
		return
	if _is_pressed and one_shot:
		return

	_is_pressed = true
	if plate_mesh != null:
		plate_mesh.position.y = _start_y - press_depth

	for path in target_nodes:
		var target := get_node_or_null(path)
		if target != null and target.has_method("activate"):
			target.activate()

	triggered.emit()
