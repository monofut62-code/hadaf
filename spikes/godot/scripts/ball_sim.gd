class_name BallSim
extends RefCounted
## Custom ball integrator (spike version). Runs on our own fixed step, not the
## engine's rigid body. Godot axes: +Y up, metres, seconds, radians.
## Constants marked (tune) are starting values, not facts from a source.

const R := 0.11            # radius, m (circumference ~0.69 m, IFAB Law 2: 68-70 cm)
const M := 0.43            # mass, kg (IFAB Law 2: 410-450 g)
const RHO := 1.225         # air density, kg/m^3
const AREA := PI * R * R
const G := Vector3(0.0, -9.81, 0.0)

var pos := Vector3(0.0, R, 0.0)
var vel := Vector3.ZERO
var spin := Vector3.ZERO   # angular velocity, rad/s, world space

var restitution := 0.62    # dry pitch (tune)
var friction := 0.55       # ball-turf (tune)
var roll_resist := 0.045   # rolling resistance coefficient (tune)
var spin_tau := 8.0        # spin decay time constant, s (tune)
var knuckle_amp := 1.2     # m/s^2 cap for low-spin wobble (tune)

var _seed := 1
var _t := 0.0


func reset(p: Vector3, seed_value: int = 1) -> void:
	pos = p
	vel = Vector3.ZERO
	spin = Vector3.ZERO
	_seed = seed_value
	_t = 0.0


## Drag coefficient with a smooth drag crisis between 12 and 15 m/s (tune to Goff data).
static func drag_coefficient(speed: float) -> float:
	var t := clampf((speed - 12.0) / 3.0, 0.0, 1.0)
	t = t * t * (3.0 - 2.0 * t)
	return lerpf(0.45, 0.17, t)


static func lift_coefficient(spin_ratio: float) -> float:
	return clampf(1.2 * spin_ratio, 0.0, 0.35)


func kick(velocity: Vector3, angular: Vector3) -> void:
	vel = velocity
	spin = angular


func step(dt: float) -> void:
	_t += dt
	var speed := vel.length()
	var acc := G
	if speed > 0.01:
		acc += -0.5 * RHO * AREA * drag_coefficient(speed) * speed * vel / M
		var w := spin.length()
		if w > 0.01:
			var cl := lift_coefficient(R * w / speed)
			var dir := spin.cross(vel).normalized()
			acc += 0.5 * RHO * AREA * cl * speed * speed * dir / M
		elif speed > 15.0 and pos.y > R + 0.05:
			# Bounded, seeded knuckle wobble for near-zero spin (deterministic).
			var side := Vector3.UP.cross(vel).normalized()
			var phase := float(_seed % 997) * 0.37
			acc += side * knuckle_amp * sin(_t * 9.0 + phase)
	vel += acc * dt
	pos += vel * dt
	spin *= exp(-dt / spin_tau)
	_ground(dt)


func _ground(dt: float) -> void:
	if pos.y > R:
		return
	pos.y = R
	var n := Vector3.UP
	if vel.y < -0.4:
		# Bounce: normal restitution plus tangential friction impulse with spin transfer.
		var vy_in := -vel.y
		vel.y = vy_in * restitution
		var vt := Vector3(vel.x, 0.0, vel.z)
		var slip := vt + spin.cross(-R * n)
		var slip_len := slip.length()
		if slip_len > 1e-4:
			var k := minf(friction * (1.0 + restitution) * vy_in / slip_len, 2.0 / 7.0)
			var dv := -slip * k
			vel += dv
			spin += (5.0 / (2.0 * R)) * (-n).cross(dv)
	else:
		vel.y = 0.0
		var vt := Vector3(vel.x, 0.0, vel.z)
		var s := vt.length()
		if s > 1e-4:
			var dec := roll_resist * 9.81 * dt
			vt = vt * maxf(s - dec, 0.0) / s
		vel = Vector3(vt.x, 0.0, vt.z)
		spin = Vector3(spin.x, spin.y * 0.98, spin.z)
		var roll := n.cross(vt) / R
		spin.x = roll.x
		spin.z = roll.z
