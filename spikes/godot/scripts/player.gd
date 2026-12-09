extends Node3D
## Spike player: the simulated root moves from attributes; animation follows it.
## The kick uses contact metadata from the glTF (contact frame, bone, ideal ball offset).

signal kicked(contact_error_m: float)

const KICK_CONTACT_FRAME := 16
const ANIM_FPS := 30.0
const CONTACT_OFFSET := Vector3(-0.10, 0.11, 0.25) # ideal ball centre in root space (glTF axes)

@export var top_speed := 8.5        # m/s (attribute -> parameter, tune)
@export var accel := 6.0            # m/s^2 (tune)
@export var turn_slow := 720.0      # deg/s turn rate at standstill (tune)
@export var turn_fast := 200.0      # deg/s turn rate at top speed (tune)

var speed := 0.0
var heading := 0.0                  # radians, 0 = facing +Z
var desired_dir := Vector3.ZERO
var ball: BallSim
var kick_dir := Vector3.FORWARD
var _anim: AnimationPlayer
var _kick_t := -1.0


func setup(color: Color) -> void:
	var model: Node3D = load("res://assets/character.glb").instantiate()
	add_child(model)
	_anim = model.find_child("AnimationPlayer", true, false)
	for n in ["idle", "run"]:
		if _anim.has_animation(n):
			_anim.get_animation(n).loop_mode = Animation.LOOP_LINEAR
	var mat := StandardMaterial3D.new()
	mat.albedo_color = color
	for mi in model.find_children("*", "MeshInstance3D", true, false):
		(mi as MeshInstance3D).material_override = mat
	_anim.play("idle")


func is_kicking() -> bool:
	return _kick_t >= 0.0


func start_kick(direction: Vector3) -> void:
	if is_kicking():
		return
	kick_dir = direction.normalized()
	_kick_t = 0.0
	speed = 0.0
	_anim.play("kick")


func sim_step(dt: float) -> void:
	if is_kicking():
		var before := _kick_t
		_kick_t += dt
		var tc := KICK_CONTACT_FRAME / ANIM_FPS
		if before < tc and _kick_t >= tc:
			_contact()
		if _kick_t >= 30.0 / ANIM_FPS:
			_kick_t = -1.0
			_anim.play("idle")
		return
	var want := desired_dir.length() > 0.1
	var target_speed := top_speed if want else 0.0
	speed = move_toward(speed, target_speed * minf(desired_dir.length(), 1.0), accel * dt)
	if want:
		var target_heading := atan2(desired_dir.x, desired_dir.z)
		var rate := deg_to_rad(lerpf(turn_slow, turn_fast, speed / top_speed))
		var diff := wrapf(target_heading - heading, -PI, PI)
		heading += clampf(diff, -rate * dt, rate * dt)
		# sharp cuts cost speed (momentum model, tune)
		speed *= 1.0 - clampf(absf(diff) / PI, 0.0, 1.0) * 0.6 * dt * 4.0
	var fwd := Vector3(sin(heading), 0.0, cos(heading))
	position += fwd * speed * dt
	rotation.y = heading
	if speed > 0.5:
		if _anim.current_animation != "run":
			_anim.play("run", 0.15)
		_anim.speed_scale = clampf(speed / 6.0, 0.6, 1.6)
	else:
		if _anim.current_animation != "idle":
			_anim.play("idle", 0.2)
		_anim.speed_scale = 1.0


func ideal_root_for_ball(ball_pos: Vector3, facing: Vector3) -> Vector3:
	var h := atan2(facing.x, facing.z)
	var off := Vector3(CONTACT_OFFSET.x, 0.0, CONTACT_OFFSET.z).rotated(Vector3.UP, h)
	return Vector3(ball_pos.x, 0.0, ball_pos.z) - off


func _contact() -> void:
	var h := rotation.y
	var foot := position + CONTACT_OFFSET.rotated(Vector3.UP, h)
	var err := foot.distance_to(ball.pos)
	kicked.emit(err)
	if err < 0.6:
		var dir := kick_dir
		dir.y = 0.0
		dir = dir.normalized()
		var v := (dir * cos(deg_to_rad(14.0)) + Vector3.UP * sin(deg_to_rad(14.0))) * 24.0
		var side := randf_range(-9.0, 9.0)
		ball.kick(v, Vector3.UP * side)
