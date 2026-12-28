class_name MovingPlatform
extends AnimatableBody3D

@export var move_offset: Vector3 = Vector3(0.0, 4.0, 0.0)
@export var travel_time: float = 2.4
@export var pause_time: float = 0.6
@export var start_active: bool = true

var _origin: Vector3
var _active: bool = true
var _time: float = 0.0
var _going_forward: bool = true
var _wait_timer: float = 0.0


func _ready() -> void:
	_origin = global_position
	_active = start_active
	sync_to_physics = true


func activate() -> void:
	_active = true


func deactivate() -> void:
	_active = false


func _physics_process(delta: float) -> void:
	if not _active or travel_time <= 0.01:
		return

	if _wait_timer > 0.0:
		_wait_timer -= delta
		return

	if _going_forward:
		_time += delta / travel_time
		if _time >= 1.0:
			_time = 1.0
			_going_forward = false
			_wait_timer = pause_time
	else:
		_time -= delta / travel_time
		if _time <= 0.0:
			_time = 0.0
			_going_forward = true
			_wait_timer = pause_time

	var eased: float = smoothstep(0.0, 1.0, _time)
	global_position = _origin.lerp(_origin + move_offset, eased)
