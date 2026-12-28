class_name CrystalPickup
extends Area3D

signal collected(crystal: CrystalPickup)

@export var spin_speed: float = 2.0
@export var bob_height: float = 0.18

var _base_y: float = 0.0
var _phase: float = 0.0
var _taken: bool = false


func _ready() -> void:
	add_to_group("crystals")
	_base_y = position.y
	_phase = randf() * TAU
	body_entered.connect(_on_body_entered)


func _process(delta: float) -> void:
	if _taken:
		return
	rotate_y(spin_speed * delta)
	position.y = _base_y + sin(Time.get_ticks_msec() * 0.004 + _phase) * bob_height


func _on_body_entered(body: Node3D) -> void:
	if _taken or not body.is_in_group("player"):
		return
	_taken = true
	collected.emit(self)
	queue_free()
