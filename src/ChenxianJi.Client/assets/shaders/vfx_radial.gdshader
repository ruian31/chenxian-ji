shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_add;

uniform vec3 tint : source_color = vec3(0.55, 0.90, 1.0);
uniform float clock = 0.0;
uniform float progress = 0.6;
uniform float alpha = 1.0;
uniform int mode = 0; // 0=frost crack, 1=fire ring, 2=thunder filaments, 3=steam blast, 4=shatter fracture, 5=judgment ember fork

float hash21(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 k = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(hash21(i), hash21(i + vec2(1.0, 0.0)), k.x),
		mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), k.x),
		k.y
	);
}

float sline(float x, float w) {
	return 1.0 - smoothstep(w, w * 1.85, abs(x));
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float r = length(p);
	if (r > 0.995) discard;
	float a = atan(p.y, p.x);
	float q = r / max(progress, 0.04);
	float n = vnoise(p * 11.0 + vec2(clock * 0.9, -clock * 0.45)) * 0.68 + vnoise(p * 33.0) * 0.32;
	float paper = vnoise(p * 38.0 + vec2(clock * 0.8, -clock * 0.4));
	float mask = 1.0 - smoothstep(0.84, 0.995, r);
	float rim = r - progress;

	vec3 col = tint;
	float sig = 0.0;

	if (mode == 0) {
		// Frost Nova crystalline cracks + icy shell
		float halo = pow(max(0.0, 1.0 - q), 1.6);
		float shell = sline(q - 0.82 + (n - 0.5) * 0.10, 0.045);
		float spokes = sline(sin((a + n * 0.11) * 14.0 + r * 11.0), 0.20) * smoothstep(0.14, 0.55, q) * (1.0 - smoothstep(0.75, 1.0, q));
		float fault = sline(sin(a * 6.0 + n * 0.65 + q * 13.0), 0.15) * smoothstep(0.10, 0.42, q) * (1.0 - smoothstep(0.64, 1.0, q));
		sig = halo * 0.32 + shell * 0.58 + (spokes * 0.38 + fault * 0.46) * smoothstep(0.22, 0.76, n);
		col = mix(tint, vec3(0.92, 0.99, 1.0), clamp(shell * 0.68 + fault * 0.32, 0.0, 1.0));
	} else if (mode == 1) {
		// Fire Tornado fiery heat base
		float coil = sline(q - 0.83 + (n - 0.5) * 0.10, 0.075);
		float heat = pow(max(0.0, 1.0 - q * 0.95), 2.4);
		sig = heat * 0.65 + coil * 0.72 + n * heat * 0.55;
		col = mix(tint, vec3(1.0, 0.88, 0.52), clamp(coil * 0.55 + heat * 0.45, 0.0, 1.0));
	} else if (mode == 2) {
		// Thunder Sword-Qi radiating electric filaments
		float halo = pow(max(0.0, 1.0 - q), 1.6);
		float shell = sline(q - 0.82 + (n - 0.5) * 0.09, 0.04);
		float filaments = sline(sin(a * 11.0 + q * 3.6 + vnoise(p * 19.0) * 1.4), 0.19) * smoothstep(0.12, 0.34, q) * (1.0 - smoothstep(0.58, 1.0, q));
		sig = halo * 0.62 + shell * 0.40 + filaments * 0.74;
		col = mix(tint, vec3(0.96, 0.94, 1.0), clamp(halo * 0.5 + filaments * 0.82, 0.0, 1.0));
	} else if (mode == 3) {
		// 雪烬爆破 (Steam + warm ash front)
		float edge = 0.027 * sin(a * 19.0) + (n - 0.5) * 0.14;
		float foam = sline(rim + edge, 0.042) * mix(0.52, 1.0, paper);
		float wake = sline(rim + edge + 0.14, 0.105) * smoothstep(0.16, 0.78, n);
		sig = foam * 0.90 + wake * 0.78;
		col = mix(tint, vec3(0.95, 0.96, 0.94), clamp(foam * 0.90 + wake * 0.26, 0.0, 1.0));
	} else if (mode == 4) {
		// 寒雷碎甲 (6-way brittle glacial armor shatter)
		float fault = sline(sin(a * 6.0 + r * 1.3 + (n - 0.5) * 0.36), 0.12);
		float split = sline(abs(sin(a * 3.0 - r * 3.1)) - 0.31, 0.075);
		float rng = smoothstep(0.08, 0.24, r) * (1.0 - smoothstep(progress * 0.76, progress, r));
		float ice = sline(rim + 0.032 * sin(a * 12.0), 0.026) * smoothstep(0.22, 0.62, paper);
		float facet = (fault * 0.98 + split * 0.40) * rng;
		sig = facet + ice * 0.66 + rng * smoothstep(0.40, 0.85, n) * 0.18;
		col = mix(tint, vec3(0.84, 1.0, 1.0), clamp(facet * 0.82 + ice * 0.6, 0.0, 1.0));
	} else {
		// 业火天劫 (Judgment ember forks)
		float ember = smoothstep(0.28, 0.74, paper) * exp(-abs(rim + n * 0.11) * 11.0);
		float fork = sline(sin(a * 9.0 + r * 10.4 + n * 0.82), 0.26) * smoothstep(0.12, 0.38, r) * (1.0 - smoothstep(progress * 0.75, progress, r));
		float rim_l = sline(rim - 0.025, 0.025) + 0.6 * sline(rim + 0.10, 0.020);
		sig = ember * 0.74 + fork * 0.96 + rim_l * 0.44;
		col = mix(tint, vec3(1.0, 0.78, 0.44), clamp(fork * 0.80 + rim_l * 0.45, 0.0, 1.0));
	}

	ALBEDO = col * 1.25;
	ALPHA = clamp(sig * mask * alpha, 0.0, 0.95);
}
