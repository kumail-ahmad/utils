class_name LevelController
extends Node3D

@export var level_number: int = 1
@export var level_title: String = "Mossy Sinkhole"
@export var require_all_crystals: bool = true

var _crystals_collected: int = 0
var _crystals_total: int = 0
var _elapsed: float = 0.0
var _completed: bool = false
var _paused: bool = false

var _player: RockCraxPlayer
var _exit: LevelExit
var _hud: RockCraxHUD


func _ready() -> void:
	GameState.current_level_index = maxi(0, level_number - 1)

	_player = get_tree().get_first_node_in_group("player") as RockCraxPlayer
	_exit = _find_first_exit(self)
	_hud = _find_first_hud(self)

	if _hud == null:
		_hud = RockCraxHUD.new()
		add_child(_hud)

	var crystals := get_tree().get_nodes_in_group("crystals")
	_crystals_total = crystals.size()
	for c in crystals:
		if c is CrystalPickup:
			c.collected.connect(_on_crystal_collected)

	if _exit != null:
		_exit.set_unlocked(not require_all_crystals or _crystals_total == 0)
		_exit.level_reached.connect(_on_exit_reached)

	if _player != null:
		_player.dash_cooldown_changed.connect(_hud.set_dash_ratio)

	_hud.next_requested.connect(func() -> void: GameState.next_level())
	_hud.retry_requested.connect(_restart_level)
	_hud.resume_requested.connect(_toggle_pause)
	_hud.update_header(level_number, GameState.get_level_count(), level_title)
	_hud.update_crystals(_crystals_collected, _crystals_total)


func _process(delta: float) -> void:
	if Input.is_action_just_pressed("restart"):
		_restart_level()
		return
	if Input.is_action_just_pressed("pause") and not _completed:
		_toggle_pause()
		return

	if not _completed and not _paused:
		_elapsed += delta
		_hud.update_timer(_elapsed)


func _on_crystal_collected(_crystal: CrystalPickup) -> void:
	_crystals_collected += 1
	_hud.update_crystals(_crystals_collected, _crystals_total)
	if _exit != null and (not require_all_crystals or _crystals_collected >= _crystals_total):
		_exit.set_unlocked(true)
		_hud.show_banner("Exit Portal Unlocked!")


func _on_exit_reached() -> void:
	if _completed:
		return
	_completed = true
	if _player != null:
		_player.set_controls_locked(true)
	GameState.complete_current_level(_elapsed)
	_hud.show_level_complete(level_title, _elapsed, GameState.has_next_level())


func _toggle_pause() -> void:
	_paused = not _paused
	if _player != null:
		_player.set_controls_locked(_paused)
	_hud.set_paused(_paused)


func _restart_level() -> void:
	get_tree().reload_current_scene()


func _find_first_exit(node: Node) -> LevelExit:
	if node is LevelExit:
		return node
	for child in node.get_children():
		var found := _find_first_exit(child)
		if found != null:
			return found
	return null


func _find_first_hud(node: Node) -> RockCraxHUD:
	if node is RockCraxHUD:
		return node
	for child in node.get_children():
		var found := _find_first_hud(child)
		if found != null:
			return found
	return null
