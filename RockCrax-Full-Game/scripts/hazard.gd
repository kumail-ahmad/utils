class_name CavernHazard
extends Area3D

@export var reset_to_checkpoint: bool = true


func _ready() -> void:
	body_entered.connect(_on_body_entered)


func _on_body_entered(body: Node3D) -> void:
	if body.is_in_group("player") and body.has_method("kill_player"):
		if reset_to_checkpoint:
			body.kill_player()
