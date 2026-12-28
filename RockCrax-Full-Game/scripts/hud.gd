class_name RockCraxHUD
extends CanvasLayer

signal next_requested
signal retry_requested
signal resume_requested

var _title_label: Label
var _crystal_label: Label
var _timer_label: Label
var _banner_label: Label
var _dash_bar: ProgressBar

var _overlay_panel: PanelContainer
var _overlay_title: Label
var _overlay_info: Label
var _next_btn: Button
var _resume_btn: Button
var _retry_btn: Button

var _banner_timer: float = 0.0


func _ready() -> void:
	_build_ui()


func _process(delta: float) -> void:
	if _banner_timer > 0.0:
		_banner_timer -= delta
		if _banner_timer <= 0.0:
			_banner_label.visible = false


func _build_ui() -> void:
	var root := Control.new()
	root.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(root)

	var top_box := PanelContainer.new()
	top_box.position = Vector2(18, 18)
	root.add_child(top_box)

	var vbox := VBoxContainer.new()
	top_box.add_child(vbox)

	_title_label = Label.new()
	_title_label.text = "Level 1/7: Mossy Sinkhole"
	vbox.add_child(_title_label)

	_crystal_label = Label.new()
	_crystal_label.text = "Crystals: 0 / 0"
	vbox.add_child(_crystal_label)

	_timer_label = Label.new()
	_timer_label.text = "Time: 00:00.0"
	vbox.add_child(_timer_label)

	_dash_bar = ProgressBar.new()
	_dash_bar.custom_minimum_size = Vector2(190, 14)
	_dash_bar.max_value = 1.0
	_dash_bar.value = 1.0
	_dash_bar.show_percentage = false
	vbox.add_child(_dash_bar)

	_banner_label = Label.new()
	_banner_label.anchor_left = 0.5
	_banner_label.anchor_right = 0.5
	_banner_label.offset_left = -180
	_banner_label.offset_right = 180
	_banner_label.offset_top = 24
	_banner_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_banner_label.visible = false
	root.add_child(_banner_label)

	var controls_hint := Label.new()
	controls_hint.text = "WASD: Move | Shift: Sprint | Space x2: Double Jump | F: Dash | R: Restart | Tab: Pause"
	controls_hint.anchor_top = 1.0
	controls_hint.anchor_bottom = 1.0
	controls_hint.offset_left = 18
	controls_hint.offset_top = -32
	root.add_child(controls_hint)

	_overlay_panel = PanelContainer.new()
	_overlay_panel.anchor_left = 0.5
	_overlay_panel.anchor_top = 0.5
	_overlay_panel.anchor_right = 0.5
	_overlay_panel.anchor_bottom = 0.5
	_overlay_panel.offset_left = -170
	_overlay_panel.offset_right = 170
	_overlay_panel.offset_top = -120
	_overlay_panel.offset_bottom = 120
	_overlay_panel.visible = false
	root.add_child(_overlay_panel)

	var ov_box := VBoxContainer.new()
	_overlay_panel.add_child(ov_box)

	_overlay_title = Label.new()
	_overlay_title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	ov_box.add_child(_overlay_title)

	_overlay_info = Label.new()
	_overlay_info.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	ov_box.add_child(_overlay_info)

	_resume_btn = Button.new()
	_resume_btn.text = "Resume"
	_resume_btn.pressed.connect(func() -> void: resume_requested.emit())
	ov_box.add_child(_resume_btn)

	_next_btn = Button.new()
	_next_btn.text = "Next Level"
	_next_btn.pressed.connect(func() -> void: next_requested.emit())
	ov_box.add_child(_next_btn)

	_retry_btn = Button.new()
	_retry_btn.text = "Restart Level"
	_retry_btn.pressed.connect(func() -> void: retry_requested.emit())
	ov_box.add_child(_retry_btn)


func update_header(num: int, total: int, title: String) -> void:
	_title_label.text = "Level %d/%d: %s" % [num, total, title]


func update_crystals(collected: int, total: int) -> void:
	_crystal_label.text = "Crystals: %d / %d" % [collected, total]


func update_timer(seconds: float) -> void:
	var mins: int = int(seconds / 60.0)
	var rem: float = fmod(seconds, 60.0)
	_timer_label.text = "Time: %02d:%04.1f" % [mins, rem]


func set_dash_ratio(ratio: float) -> void:
	_dash_bar.value = clampf(ratio, 0.0, 1.0)


func show_banner(text: String) -> void:
	_banner_label.text = text
	_banner_label.visible = true
	_banner_timer = 3.0


func set_paused(paused: bool) -> void:
	_overlay_panel.visible = paused
	_overlay_title.text = "PAUSED"
	_overlay_info.text = "Take a breather."
	_resume_btn.visible = true
	_next_btn.visible = false


func show_level_complete(title: String, elapsed: float, has_next: bool) -> void:
	_overlay_panel.visible = true
	_overlay_title.text = "LEVEL COMPLETE!" if has_next else "CAVERN CONQUERED!"
	_overlay_info.text = "%s cleared in %.1fs" % [title, elapsed]
	_resume_btn.visible = false
	_next_btn.visible = has_next
