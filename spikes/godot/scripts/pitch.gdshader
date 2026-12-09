shader_type spatial;
// Spike pitch: mowing stripes and Law 1 markings drawn analytically (metres).
uniform vec3 grass_a : source_color = vec3(0.16, 0.40, 0.14);
uniform vec3 grass_b : source_color = vec3(0.19, 0.46, 0.16);
uniform float line_w = 0.12;
varying vec2 p;

void vertex() { p = VERTEX.xz; }

float on_line(float d) { return 1.0 - smoothstep(line_w * 0.5, line_w * 0.5 + 0.03, abs(d)); }
float rect_sd(vec2 q, vec2 c, vec2 h) {
	vec2 d = abs(q - c) - h;
	return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0);
}

void fragment() {
	float stripe = mod(floor((p.x + 52.5) / 5.25), 2.0);
	vec3 col = mix(grass_a, grass_b, stripe);
	col *= 0.93 + 0.07 * fract(sin(dot(floor(p * 4.0), vec2(12.9898, 78.233))) * 43758.5453);
	float L = on_line(rect_sd(p, vec2(0.0), vec2(52.5, 34.0)));
	L = max(L, on_line(p.x) * step(abs(p.y), 34.0));
	L = max(L, on_line(length(p) - 9.15));
	L = max(L, 1.0 - smoothstep(0.15, 0.18, length(p)));
	for (int i = 0; i < 2; i++) {
		float sx = i == 0 ? -1.0 : 1.0;
		L = max(L, on_line(rect_sd(p, vec2(sx * (52.5 - 8.25), 0.0), vec2(8.25, 20.16))));
		L = max(L, on_line(rect_sd(p, vec2(sx * (52.5 - 2.75), 0.0), vec2(2.75, 9.16))));
		vec2 spot = vec2(sx * 41.5, 0.0);
		L = max(L, 1.0 - smoothstep(0.11, 0.14, length(p - spot)));
		L = max(L, on_line(length(p - spot) - 9.15) * step(abs(p.x), 52.5 - 16.5));
	}
	ALBEDO = mix(col, vec3(0.92), L);
	ROUGHNESS = 0.95;
}
