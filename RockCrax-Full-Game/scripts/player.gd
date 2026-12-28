class_name RockCraxPlayer
extends CharacterBody3D

signal died
signal dash_cooldown_changed(ready_ratio: float)

@export var walk_speed: float = 6.5
@export var sprint_speed: float = 10.2
@export var jump_velocity: float = 8.4
@export var dash_speed: float = 19.0
@export var dash_duration: float = 0.18
@export var dash_cooldown: float = 1.15
@export var mouse_sensitivity: float = 0.0024
@export var fall_limit_y: float = -22.0
@export var third_person_distance: float = 4.6

@onready var camera_pivot: Node3D = get_node_or_null("CameraPivot")
@onready var spring_arm: SpringArm3D = get_node_or_null("CameraPivot/SpringArm3D")
@onready var mesh_root: Node3D = get_node_or_null("Visuals")

var gravity: float = ProjectSettings.get_setting("physics/3d/default_gravity")
var spawn_point: Vector3 = Vector3.ZERO
var controls_locked: bool = false
var is_first_person: bool = true

var _jumps_left: int = 2
var _coyote_timer: float = 0.0
var _dash_timer: float = 0.0
var _dash_cd_timer: float = 0.0
var _dash_dir: Vector3 = Vector3.ZERO
var _is_dead: bool = false


func _ready() -> void:
	add_to_group("player")
	spawn_point = global_position
	floor_snap_length = 0.35
	floor_max_angle = deg_to_rad(50.0)
	if spring_arm != null:
		spring_arm.add_excluded_object(get_rid())
	_apply_view_mode()
	Input.mouse_mode = Input.MOUSE_MODE_CAPTURED


func _apply_view_mode() -> void:
	if mesh_root != null:
		mesh_root.visible = not is_first_person
	if spring_arm != null:
		spring_arm.spring_length = 0.0 if is_first_person else third_person_distance


func set_spawn_point(pos: Vector3) -> void:
	spawn_point = pos


func set_controls_locked(locked: bool) -> void:
	controls_locked = locked
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE if locked else Input.MOUSE_MODE_CAPTURED


func _unhandled_input(event: InputEvent) -> void:
	if controls_locked or _is_dead:
		return

	if event.is_action_pressed("switch_view"):
		is_first_person = not is_first_person
		_apply_view_mode()

	if event is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		rotate_y(-event.relative.x * mouse_sensitivity)
		if camera_pivot != null:
			camera_pivot.rotate_x(-event.relative.y * mouse_sensitivity)
			camera_pivot.rotation.x = clampf(camera_pivot.rotation.x, deg_to_rad(-68.0), deg_to_rad(62.0))

	if event is InputEventMouseButton and event.pressed and Input.mouse_mode != Input.MOUSE_MODE_CAPTURED:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED


func _physics_process(delta: float) -> void:
	if controls_locked or _is_dead:
		return

	if _dash_cd_timer > 0.0:
		_dash_cd_timer = maxf(0.0, _dash_cd_timer - delta)
	dash_cooldown_changed.emit(1.0 - (_dash_cd_timer / dash_cooldown))

	if is_on_floor():
		_coyote_timer = 0.14
		_jumps_left = 2
	else:
		_coyote_timer = maxf(0.0, _coyote_timer - delta)
		velocity.y -= gravity * delta

	var input_vec := Input.get_vector("move_left", "move_right", "move_forward", "move_back")
	var move_dir := (transform.basis * Vector3(input_vec.x, 0.0, input_vec.y)).normalized()

	if Input.is_action_just_pressed("jump"):
		if _coyote_timer > 0.0 or _jumps_left > 0:
			velocity.y = jump_velocity
			_jumps_left = maxi(0, _jumps_left - 1)
			_coyote_timer = 0.0

	if Input.is_action_just_pressed("dash") and _dash_cd_timer <= 0.0 and _dash_timer <= 0.0:
		_dash_dir = move_dir if move_dir != Vector3.ZERO else -transform.basis.z
		_dash_timer = dash_duration
		_dash_cd_timer = dash_cooldown

	if _dash_timer > 0.0:
		_dash_timer -= delta
		velocity.x = _dash_dir.x * dash_speed
		velocity.z = _dash_dir.z * dash_speed
		velocity.y = maxf(velocity.y, 0.0)
	else:
		var speed: float = sprint_speed if Input.is_action_pressed("sprint") else walk_speed
		if move_dir != Vector3.ZERO:
			velocity.x = move_toward(velocity.x, move_dir.x * speed, 42.0 * delta)
			velocity.z = move_toward(velocity.z, move_dir.z * speed, 42.0 * delta)
		else:
			velocity.x = move_toward(velocity.x, 0.0, 36.0 * delta)
			velocity.z = move_toward(velocity.z, 0.0, 36.0 * delta)

	move_and_slide()

	if global_position.y < fall_limit_y:
		kill_player()


func kill_player() -> void:
	if _is_dead:
		return
	_is_dead = true
	died.emit()
	GameState.record_death()
	await get_tree().create_timer(0.35).timeout
	global_position = spawn_point
	velocity = Vector3.ZERO
	_jumps_left = 2
	_is_dead = false
