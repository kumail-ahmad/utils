extends Node

const SAVE_PATH := "user://rockcrax_save.json"

const LEVELS: Array[Dictionary] = [
	{"id": 1, "name": "Mossy Sinkhole", "scene": "res://scenes/levels/level_01.tscn"},
	{"id": 2, "name": "Crystal Bridge", "scene": "res://scenes/levels/level_02.tscn"},
	{"id": 3, "name": "Echo Shaft", "scene": "res://scenes/levels/level_03.tscn"},
	{"id": 4, "name": "Crushing Quarry", "scene": "res://scenes/levels/level_04.tscn"},
	{"id": 5, "name": "Magma Vent", "scene": "res://scenes/levels/level_05.tscn"},
	{"id": 6, "name": "Geode Spire", "scene": "res://scenes/levels/level_06.tscn"},
	{"id": 7, "name": "Core Escape", "scene": "res://scenes/levels/level_07.tscn"}
]

var current_level_index: int = 0
var highest_unlocked: int = 0
var total_deaths: int = 0
var best_times: Dictionary = {}


func _ready() -> void:
	load_progress()


func get_level_count() -> int:
	return LEVELS.size()


func get_level_info(index: int) -> Dictionary:
	var clamped: int = clampi(index, 0, LEVELS.size() - 1)
	return LEVELS[clamped]


func start_level(index: int) -> void:
	current_level_index = clampi(index, 0, LEVELS.size() - 1)
	var path: String = LEVELS[current_level_index]["scene"]
	if ResourceLoader.exists(path):
		get_tree().change_scene_to_file(path)
	else:
		push_warning("Level scene not created yet: " + path)


func complete_current_level(elapsed_seconds: float) -> void:
	var key := str(current_level_index + 1)
	if not best_times.has(key) or elapsed_seconds < float(best_times[key]):
		best_times[key] = snappedf(elapsed_seconds, 0.01)
	if current_level_index + 1 > highest_unlocked and current_level_index + 1 < LEVELS.size():
		highest_unlocked = current_level_index + 1
	save_progress()


func has_next_level() -> bool:
	return current_level_index + 1 < LEVELS.size()


func next_level() -> void:
	if has_next_level():
		start_level(current_level_index + 1)


func record_death() -> void:
	total_deaths += 1
	save_progress()


func save_progress() -> void:
	var data := {
		"highest_unlocked": highest_unlocked,
		"total_deaths": total_deaths,
		"best_times": best_times
	}
	var f := FileAccess.open(SAVE_PATH, FileAccess.WRITE)
	if f != null:
		f.store_string(JSON.stringify(data, "\t"))
		f.close()


func load_progress() -> void:
	if not FileAccess.file_exists(SAVE_PATH):
		return
	var f := FileAccess.open(SAVE_PATH, FileAccess.READ)
	if f == null:
		return
	var parsed: Variant = JSON.parse_string(f.get_as_text())
	f.close()
	if parsed is Dictionary:
		highest_unlocked = int(parsed.get("highest_unlocked", 0))
		total_deaths = int(parsed.get("total_deaths", 0))
		var bt: Variant = parsed.get("best_times", {})
		if bt is Dictionary:
			best_times = bt
