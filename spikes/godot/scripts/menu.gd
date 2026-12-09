extends Control
## Spike menu: Arabic / English, mirrored RTL layout, mixed-direction text,
## numeral-style setting. All strings come from i18n/strings.csv.
## Args: --shots=DIR  -> saves en.png, ar.png, ar_eastern.png then quits.

var eastern_digits := false
var _labels: Dictionary = {}
var _root: VBoxContainer


func _ready() -> void:
	set_anchors_preset(Control.PRESET_FULL_RECT)
	var theme := Theme.new()
	var f := FontFile.new()
	f.load_dynamic_font("res://assets/fonts/IBMPlexSansArabic-Regular.ttf")
	theme.default_font = f
	theme.default_font_size = 30
	self.theme = theme
	var bg := ColorRect.new()
	bg.color = Color(0.06, 0.08, 0.12)
	bg.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(bg)
	var margin := MarginContainer.new()
	margin.set_anchors_preset(Control.PRESET_FULL_RECT)
	for side in ["left", "right", "top", "bottom"]:
		margin.add_theme_constant_override("margin_" + side, 64)
	add_child(margin)
	_root = VBoxContainer.new()
	_root.add_theme_constant_override("separation", 22)
	margin.add_child(_root)
	# top bar: profile at the start edge, budget at the end edge (mirrors in RTL)
	var top := HBoxContainer.new()
	_root.add_child(top)
	_labels["PROFILE"] = _label(top, 24)
	var spacer := Control.new()
	spacer.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	top.add_child(spacer)
	_labels["BUDGET"] = _label(top, 24)
	_labels["TITLE"] = _label(_root, 64)
	_labels["SUBTITLE"] = _label(_root, 26)
	_labels["NEXT_MATCH"] = _label(_root, 30)
	_labels["MIXED"] = _label(_root, 30)
	_labels["SCORE"] = _label(_root, 30)
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 18)
	_root.add_child(row)
	for k in ["KICKOFF", "CAREER", "SETTINGS"]:
		var b := Button.new()
		b.custom_minimum_size = Vector2(300, 90)
		if k == "KICKOFF":
			b.custom_minimum_size = Vector2(420, 90)
		row.add_child(b)
		_labels[k] = b
	var row2 := HBoxContainer.new()
	_root.add_child(row2)
	var lang := Button.new()
	lang.pressed.connect(_toggle_lang)
	row2.add_child(lang)
	_labels["LANG_TOGGLE"] = lang
	var dig := Button.new()
	dig.pressed.connect(func(): eastern_digits = not eastern_digits; _refresh())
	row2.add_child(dig)
	_labels["DIGITS_TOGGLE"] = dig
	_set_locale("en")
	var args := OS.get_cmdline_user_args()
	for a in args:
		if a.begins_with("--shots="):
			_shots(a.trim_prefix("--shots="))


func _label(parent: Node, size: int) -> Label:
	var l := Label.new()
	l.add_theme_font_size_override("font_size", size)
	parent.add_child(l)
	return l


func _digits(s: String) -> String:
	if not eastern_digits:
		return s
	var out := ""
	for ch in s:
		var c := ch.unicode_at(0)
		out += String.chr(0x0660 + c - 48) if c >= 48 and c <= 57 else ch
	return out


func _set_locale(loc: String) -> void:
	TranslationServer.set_locale(loc)
	layout_direction = Control.LAYOUT_DIRECTION_RTL if loc == "ar" else Control.LAYOUT_DIRECTION_LTR
	_refresh()


func _toggle_lang() -> void:
	_set_locale("en" if TranslationServer.get_locale().begins_with("ar") else "ar")


func _refresh() -> void:
	for k in _labels:
		var txt := tr(k)
		txt = txt.format({"home": tr("CLUB_HOME"), "away": tr("CLUB_AWAY"), "season": "2026/27",
			"round": "12", "amount": "12.5", "a": "2", "b": "1"})
		var node = _labels[k]
		node.text = _digits(txt)
		# Godot maps LEFT to the start edge under RTL, so no manual flip is needed.
	# Labels and buttons auto-translate by default; we set text ourselves.
	for k in _labels:
		_labels[k].auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED


func _shots(dir: String) -> void:
	for cfg in [["en", false, "en.png"], ["ar", false, "ar.png"], ["ar", true, "ar_eastern.png"]]:
		eastern_digits = cfg[1]
		_set_locale(cfg[0])
		for i in 3:
			await RenderingServer.frame_post_draw
		get_viewport().get_texture().get_image().save_png(dir.path_join(cfg[2]))
	get_tree().quit()
