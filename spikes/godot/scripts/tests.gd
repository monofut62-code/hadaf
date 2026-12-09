extends SceneTree
## Headless spike tests:  godot --headless --path spikes/godot -s res://scripts/tests.gd

const DT := 1.0 / 120.0
var failures := 0


func check(name: String, ok: bool, detail: String) -> void:
	print(("PASS " if ok else "FAIL ") + name + "  " + detail)
	if not ok:
		failures += 1


func fly(v0: Vector3, w0: Vector3, seed_value: int) -> Dictionary:
	var b := BallSim.new()
	b.reset(Vector3(0, BallSim.R, 0), seed_value)
	b.kick(v0, w0)
	var apex := 0.0
	var steps := 0
	while steps < 120 * 10:
		b.step(DT)
		steps += 1
		apex = maxf(apex, b.pos.y)
		if b.pos.y <= BallSim.R + 1e-6 and steps > 5:
			break
	return {"pos": b.pos, "apex": apex, "steps": steps}


func _init() -> void:
	var t0 := Time.get_ticks_usec()
	# 1. Drag crisis shape
	check("drag_low_speed", is_equal_approx(BallSim.drag_coefficient(8.0), 0.45), "Cd(8)=%.3f" % BallSim.drag_coefficient(8.0))
	check("drag_high_speed", is_equal_approx(BallSim.drag_coefficient(20.0), 0.17), "Cd(20)=%.3f" % BallSim.drag_coefficient(20.0))
	var mid := BallSim.drag_coefficient(13.5)
	check("drag_crisis_monotonic", mid < 0.45 and mid > 0.17, "Cd(13.5)=%.3f" % mid)

	# 2. Trajectory sanity: 25 m/s at 20 deg, no spin. Vacuum range is 40.9 m; drag must shorten it.
	var a := deg_to_rad(20.0)
	var r1 := fly(Vector3(0, sin(a), -cos(a)) * 25.0, Vector3.ZERO, 7)
	var range1 := Vector2(r1.pos.x, r1.pos.z).length()
	check("range_25ms_20deg", range1 > 28.0 and range1 < 40.0, "range=%.2f m apex=%.2f m (band 28-40, estimate)" % [range1, r1.apex])

	# 3. Magnus: side spin (around +Y) must curve the ball sideways.
	var r2 := fly(Vector3(0, sin(a), -cos(a)) * 25.0, Vector3(0, 8.0, 0), 7)
	check("magnus_curve", absf(r2.pos.x) > 1.0, "lateral=%.2f m with 8 rad/s side spin" % r2.pos.x)

	# 4. Topspin dips: lower apex than backspin
	var top := fly(Vector3(0, sin(a), -cos(a)) * 25.0, Vector3(-10.0, 0, 0), 7)
	var back := fly(Vector3(0, sin(a), -cos(a)) * 25.0, Vector3(10.0, 0, 0), 7)
	check("topspin_vs_backspin", top.apex < back.apex, "apex top=%.2f back=%.2f" % [top.apex, back.apex])

	# 5. Determinism: same inputs and seed give bit-identical results.
	var d1 := fly(Vector3(3, 6, -22), Vector3(0, 2, 1), 42)
	var d2 := fly(Vector3(3, 6, -22), Vector3(0, 2, 1), 42)
	check("determinism", d1.pos == d2.pos and d1.steps == d2.steps, "pos=%s" % str(d1.pos))

	# 6. Rolling ball stops in a plausible distance (8 m/s ground pass).
	var b := BallSim.new()
	b.reset(Vector3(0, BallSim.R, 0))
	b.kick(Vector3(0, 0, -8.0), Vector3.ZERO)
	var n := 0
	while b.vel.length() > 0.05 and n < 120 * 60:
		b.step(DT)
		n += 1
	var dist := absf(b.pos.z)
	check("roll_distance_8ms", dist > 30.0 and dist < 90.0, "stopped after %.1f m in %.1f s (band 30-90, estimate)" % [dist, n * DT])

	# 7. Cost: 10,000 integrator steps
	var c0 := Time.get_ticks_usec()
	var bb := BallSim.new()
	bb.kick(Vector3(5, 8, -20), Vector3(1, 3, 0))
	for i in 10000:
		bb.step(DT)
	var us := float(Time.get_ticks_usec() - c0) / 10000.0
	check("integrator_cost", us < 50.0, "%.2f us per step (GDScript)" % us)

	print("SUMMARY failures=%d time_ms=%.1f" % [failures, (Time.get_ticks_usec() - t0) / 1000.0])
	quit(1 if failures > 0 else 0)
