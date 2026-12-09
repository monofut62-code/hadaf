extends Node3D
## Phase 2 spike scene, built from code: pitch, goals, stands with card crowd,
## 22 players, custom-integrated ball, broadcast camera, benchmark logger.
##
## User args (after `--`):
##   --bench=SECONDS      run the automatic scenario and log frame times, then quit
##   --scale=0.67         3D resolution scale (FSR 1 upscaling when < 1)
##   --crowd=20000        number of crowd cards
##   --out=PATH           benchmark JSON output path
##   --shot=PATH          save a screenshot after 4 s
##   --manual             keyboard control of player 1 (WASD + Space)

const PITCH_L := 105.0
const PITCH_W := 68.0
const BALL_DT := 1.0 / 120.0

var args := {}
var ball := BallSim.new()
var ball_mesh: MeshInstance3D
var players: Array = []
var me
var cam: Camera3D
var hud: Label
var frame_ms: PackedFloat32Array = []
var gpu_ms: PackedFloat32Array = []
var cpu_ms: PackedFloat32Array = []
var sim_us: PackedFloat32Array = []
var contact_errors: PackedFloat32Array = []
var kicks := 0
var t := 0.0
var warmup := 3.0
var rng := RandomNumberGenerator.new()
var bot_targets: Array = []


func _ready() -> void:
	for a in OS.get_cmdline_user_args():
		var kv: PackedStringArray = a.trim_prefix("--").split("=", true, 1)
		args[kv[0]] = kv[1] if kv.size() > 1 else "1"
	rng.seed = 12345
	seed(12345)
	var vp := get_viewport()
	RenderingServer.viewport_set_measure_render_time(vp.get_viewport_rid(), true)
	var s := float(args.get("scale", "1.0"))
	if s < 0.999:
		vp.scaling_3d_mode = Viewport.SCALING_3D_MODE_FSR
		vp.scaling_3d_scale = s
	_build_env()
	_build_pitch()
	_build_goals()
	_build_stands(int(args.get("crowd", "20000")))
	_build_players()
	ball.reset(Vector3(0, BallSim.R, 0), 99)
	ball_mesh = MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = BallSim.R
	sm.height = BallSim.R * 2
	ball_mesh.mesh = sm
	var bm := StandardMaterial3D.new()
	bm.albedo_color = Color(0.95, 0.95, 0.92)
	ball_mesh.material_override = bm
	add_child(ball_mesh)
	cam = Camera3D.new()
	cam.fov = 32.0
	cam.far = 600.0
	add_child(cam)
	cam.position = Vector3(0, 24, 62)
	cam.look_at(Vector3.ZERO)
	hud = Label.new()
	hud.position = Vector2(16, 12)
	hud.add_theme_font_size_override("font_size", 20)
	var layer := CanvasLayer.new()
	layer.add_child(hud)
	add_child(layer)


func _build_env() -> void:
	var env := Environment.new()
	env.background_mode = Environment.BG_SKY
	var sky := Sky.new()
	sky.sky_material = ProceduralSkyMaterial.new()
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	var we := WorldEnvironment.new()
	we.environment = env
	add_child(we)
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-50, -35, 0)
	sun.shadow_enabled = true
	sun.directional_shadow_max_distance = 120.0
	add_child(sun)


func _build_pitch() -> void:
	var m := MeshInstance3D.new()
	var pm := PlaneMesh.new()
	pm.size = Vector2(PITCH_L + 14.0, PITCH_W + 14.0)
	m.mesh = pm
	var mat := ShaderMaterial.new()
	mat.shader = load("res://scripts/pitch.gdshader")
	m.material_override = mat
	add_child(m)


func _cyl(r: float, h: float, pos: Vector3, rot: Vector3) -> void:
	var mi := MeshInstance3D.new()
	var c := CylinderMesh.new()
	c.top_radius = r
	c.bottom_radius = r
	c.height = h
	mi.mesh = c
	mi.position = pos
	mi.rotation = rot
	add_child(mi)


func _build_goals() -> void:
	for sx in [-1.0, 1.0]:
		var x: float = sx * PITCH_L * 0.5
		_cyl(0.06, 2.44, Vector3(x, 1.22, -3.66), Vector3.ZERO)
		_cyl(0.06, 2.44, Vector3(x, 1.22, 3.66), Vector3.ZERO)
		_cyl(0.06, 7.32 + 0.12, Vector3(x, 2.44, 0), Vector3(PI / 2, 0, 0))


func _build_stands(crowd: int) -> void:
	var stand_mat := StandardMaterial3D.new()
	stand_mat.albedo_color = Color(0.32, 0.33, 0.36)
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.use_colors = true
	var q := QuadMesh.new()
	q.size = Vector2(0.45, 0.8)
	mm.mesh = q
	mm.instance_count = crowd
	var sides := [
		[Vector3(0, 0, -(PITCH_W * 0.5 + 8)), 0.0, PITCH_L + 10.0],
		[Vector3(0, 0, PITCH_W * 0.5 + 8), PI, PITCH_L + 10.0],
		[Vector3(-(PITCH_L * 0.5 + 8), 0, 0), PI / 2, PITCH_W + 10.0],
		[Vector3(PITCH_L * 0.5 + 8, 0, 0), -PI / 2, PITCH_W + 10.0],
	]
	for sd in sides:
		var box := MeshInstance3D.new()
		var bmesh := BoxMesh.new()
		bmesh.size = Vector3(sd[2], 12.0, 18.0)
		box.mesh = bmesh
		box.material_override = stand_mat
		box.rotation.y = sd[1]
		box.position = sd[0] + Vector3(0, 0, 0)
		var out := Vector3(0, 0, -1).rotated(Vector3.UP, sd[1])
		box.position += out * 9.0 + Vector3(0, 6.0 - 4.0, 0)
		box.rotation.x = 0.0
		add_child(box)
	var crowd_mat := StandardMaterial3D.new()
	crowd_mat.vertex_color_use_as_albedo = true
	crowd_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	var mmi := MultiMeshInstance3D.new()
	mmi.multimesh = mm
	mmi.material_override = crowd_mat
	for i in crowd:
		var sd: Array = sides[i % 4]
		var along := rng.randf_range(-0.5, 0.5) * float(sd[2])
		var row := rng.randi_range(0, 30)
		var out := Vector3(0, 0, -1).rotated(Vector3.UP, sd[1])
		var right := Vector3(1, 0, 0).rotated(Vector3.UP, sd[1])
		var p: Vector3 = sd[0] + right * along + out * (row * 0.6) + Vector3(0, 2.5 + row * 0.38, 0)
		var basis := Basis(Vector3.UP, float(sd[1]))
		mm.set_instance_transform(i, Transform3D(basis, p))
		mm.set_instance_color(i, Color.from_hsv(rng.randf(), rng.randf_range(0.2, 0.7), rng.randf_range(0.4, 0.95)))
	add_child(mmi)


func _build_players() -> void:
	var PlayerScript := load("res://scripts/player.gd")
	for i in 22:
		var p := Node3D.new()
		p.set_script(PlayerScript)
		add_child(p)
		var home := i < 11
		p.setup(Color(0.85, 0.35, 0.1) if home else Color(0.15, 0.35, 0.8))
		p.ball = ball
		var col := i % 11
		var x := (-1.0 if home else 1.0) * (8.0 + float(col % 4) * 10.0)
		var z := -24.0 + float(col) * 4.8
		p.position = Vector3(x, 0, z)
		p.heading = rng.randf() * TAU
		players.append(p)
		bot_targets.append(p.position)
		p.kicked.connect(_on_kicked)
	me = players[0]
	me.position = Vector3(-6, 0, 3)


func _on_kicked(err: float) -> void:
	kicks += 1
	contact_errors.append(err * 100.0)


func _physics_process(dt: float) -> void:
	var t0 := Time.get_ticks_usec()
	var goal_dir := Vector3(1, 0, 0)
	# Controlled player: manual or automatic "run to the ball and shoot".
	if args.has("manual"):
		var d := Vector3(Input.get_axis("ui_left", "ui_right"), 0, Input.get_axis("ui_up", "ui_down"))
		me.desired_dir = d
		if Input.is_key_pressed(KEY_SPACE) and me.position.distance_to(Vector3(ball.pos.x, 0, ball.pos.z)) < 1.2:
			me.start_kick(Vector3(1, 0, 0).rotated(Vector3.UP, me.rotation.y - PI / 2))
	elif not me.is_kicking():
		var target: Vector3 = me.ideal_root_for_ball(ball.pos, goal_dir)
		var to: Vector3 = target - me.position
		to.y = 0
		var ball_still := ball.vel.length() < 0.2 and ball.pos.y < BallSim.R + 0.01
		if ball_still and to.length() < 0.12:
			me.position = target
			me.heading = atan2(goal_dir.x, goal_dir.z)
			me.rotation.y = me.heading
			me.start_kick(goal_dir)
		else:
			# approach from behind the ball, slow down near the target
			me.desired_dir = to.normalized() * clampf(to.length() / 3.0, 0.15, 1.0)
	# Bots wander between random targets (load test only, no AI).
	for i in range(1, players.size()):
		var p = players[i]
		var tgt: Vector3 = bot_targets[i]
		if p.position.distance_to(tgt) < 2.0:
			bot_targets[i] = Vector3(rng.randf_range(-45, 45), 0, rng.randf_range(-30, 30))
		p.desired_dir = (tgt - p.position).normalized()
	for p in players:
		p.sim_step(dt)
	# Ball: two fixed 120 Hz sub-steps per 60 Hz gameplay tick.
	ball.step(BALL_DT)
	ball.step(BALL_DT)
	var out := absf(ball.pos.x) > PITCH_L * 0.5 + 3.0 or absf(ball.pos.z) > PITCH_W * 0.5 + 3.0
	if out or (ball.vel.length() < 0.05 and absf(ball.pos.x) > 30.0):
		ball.reset(Vector3(rng.randf_range(-25, 10), BallSim.R, rng.randf_range(-20, 20)), rng.randi())
		ball_mesh.reset_physics_interpolation()
	ball_mesh.position = ball.pos
	sim_us.append(float(Time.get_ticks_usec() - t0))


func _process(delta: float) -> void:
	t += delta
	var target := Vector3(clampf(ball.pos.x, -40, 40), 0, ball.pos.z * 0.3)
	cam.position = cam.position.lerp(Vector3(target.x * 0.85, 24, 62), 1.0 - exp(-2.0 * delta))
	cam.look_at(target.lerp(Vector3(target.x, 0, 0), 0.5))
	var rid := get_viewport().get_viewport_rid()
	var g := RenderingServer.viewport_get_measured_render_time_gpu(rid)
	var c := RenderingServer.viewport_get_measured_render_time_cpu(rid) + Performance.get_monitor(Performance.TIME_PROCESS) * 1000.0
	hud.text = "%.0f fps  %.2f ms  gpu %.2f ms  kicks %d" % [Engine.get_frames_per_second(), delta * 1000.0, g, kicks]
	if t > warmup:
		frame_ms.append(delta * 1000.0)
		gpu_ms.append(g)
		cpu_ms.append(c)
	if args.has("shot") and t > 4.0 and not args.has("_shot_done"):
		args["_shot_done"] = "1"
		await RenderingServer.frame_post_draw
		get_viewport().get_texture().get_image().save_png(args["shot"])
	if args.has("bench") and t > warmup + float(args["bench"]):
		_write_bench()
		get_tree().quit()


static func pct(arr: PackedFloat32Array, p: float) -> float:
	if arr.is_empty():
		return 0.0
	var a := arr.duplicate()
	a.sort()
	return a[clampi(int(p * (a.size() - 1)), 0, a.size() - 1)]


static func mean(arr: PackedFloat32Array) -> float:
	var s := 0.0
	for v in arr:
		s += v
	return s / maxf(1.0, arr.size())


func _write_bench() -> void:
	var avg := mean(frame_ms)
	var res := {
		"engine": "Godot " + Engine.get_version_info().string,
		"renderer": RenderingServer.get_current_rendering_method(),
		"adapter": RenderingServer.get_video_adapter_name(),
		"api": RenderingServer.get_video_adapter_api_version(),
		"scale_3d": get_viewport().scaling_3d_scale,
		"window": str(get_viewport().get_visible_rect().size),
		"crowd_cards": int(args.get("crowd", "20000")),
		"players": players.size(),
		"frames": frame_ms.size(),
		"avg_fps": 1000.0 / avg,
		"avg_frame_ms": avg,
		"p99_frame_ms": pct(frame_ms, 0.99),
		"one_percent_low_fps": 1000.0 / pct(frame_ms, 0.99),
		"max_frame_ms": pct(frame_ms, 1.0),
		"hitches_over_50ms": _count_over(frame_ms, 50.0),
		"avg_gpu_ms": mean(gpu_ms),
		"p99_gpu_ms": pct(gpu_ms, 0.99),
		"avg_sim_us_per_tick": mean(sim_us),
		"p99_sim_us_per_tick": pct(sim_us, 0.99),
		"draw_calls": Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME),
		"video_mem_mb": Performance.get_monitor(Performance.RENDER_VIDEO_MEM_USED) / 1048576.0,
		"static_mem_mb": Performance.get_monitor(Performance.MEMORY_STATIC) / 1048576.0,
		"kicks": kicks,
		"contact_error_cm_median": pct(contact_errors, 0.5),
		"contact_error_cm_p95": pct(contact_errors, 0.95),
	}
	var js := JSON.stringify(res, "  ")
	print("BENCH " + JSON.stringify(res))
	if args.has("out"):
		var f := FileAccess.open(args["out"], FileAccess.WRITE)
		f.store_string(js)
		f.close()


static func _count_over(arr: PackedFloat32Array, limit: float) -> int:
	var n := 0
	for v in arr:
		if v > limit:
			n += 1
	return n
