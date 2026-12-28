extends Node3D

@onready var cam_pivot: Node3D = get_node_or_null("DioramaPivot")


func _ready() -> void:
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	_build_menu_ui()


func _process(delta: float) -> void:
	if cam_pivot != null:
		cam_pivot.rotate_y(0.14 * delta)


func _build_menu_ui() -> void:
	var layer := CanvasLayer.new()
	add_child(layer)

	var root := Control.new()
	root.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(root)

	var panel := PanelContainer.new()
	panel.anchor_left = 0.06
	panel.anchor_top = 0.12
	panel.anchor_right = 0.42
	panel.anchor_bottom = 0.88
	root.add_child(panel)

	var vbox := VBoxContainer.new()
	vbox.add_theme_constant_override("separation", 8)
	panel.add_child(vbox)

	var title := Label.new()
	title.text = "ROCKCRAX: SHATTERED CAVERN"
	title.add_theme_font_size_override("font_size", 24)
	vbox.add_child(title)

	var sub := Label.new()
	sub.text = "7-Stage 3D First-Person Cavern Adventure\nDeaths: %d" % GameState.total_deaths
	vbox.add_child(sub)

	var play_btn := Button.new()
	play_btn.text = "Play Level 1" if GameState.highest_unlocked == 0 else "Continue (Level %d)" % (GameState.highest_unlocked + 1)
	play_btn.pressed.connect(func() -> void: GameState.start_level(GameState.highest_unlocked))
	vbox.add_child(play_btn)

	var sep := HSeparator.new()
	vbox.add_child(sep)

	var lbl := Label.new()
	lbl.text = "Select Level:"
	vbox.add_child(lbl)

	for i in range(GameState.get_level_count()):
		var info := GameState.get_level_info(i)
		var btn := Button.new()
		var key := str(i + 1)
		var best_str := ""
		if GameState.best_times.has(key):
			best_str = " (%.1fs)" % float(GameState.best_times[key])
		btn.text = "%d. %s%s" % [i + 1, info["name"], best_str]
		btn.disabled = i > GameState.highest_unlocked
		var idx := i
		btn.pressed.connect(func() -> void: GameState.start_level(idx))
		vbox.add_child(btn)
