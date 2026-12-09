shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_add;

uniform vec3 tint : source_color = vec3(1.0, 0.84, 0.48);
uniform float clock = 0.0;
uniform float head = 1.0;
uniform float alpha = 1.0;

float sline(float x, float w) {
	return 1.0 - smoothstep(w, w * 1.85, abs(x));
}

float seg_dist(vec2 p, vec2 a, vec2 b) {
	vec2 d = b - a;
	return length(p - a - d * clamp(dot(p - a, d) / dot(d, d), 0.0, 1.0));
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float r = length(p);
	if (r > 0.99) discard;
	float a = atan(p.y, p.x);
	float angle = fract(a / 6.2831853 + 0.5);

	float outside = sline(r - 0.884, 0.011) + sline(r - 0.798, 0.007);
	float inside = sline(r - 0.432, 0.009) + sline(r - 0.391, 0.006)
		+ sline(r - 0.579, 0.005) * step(0.26, fract(angle * 20.0));
	float notch = sline(sin(a * 26.0), 0.24) * smoothstep(0.89, 0.917, r) * (1.0 - smoothstep(0.942, 0.957, r));
	float axis = max(abs(p.x), abs(p.y));
	float seal = max(sline(axis - 0.34, 0.008), sline(abs(p.x) + abs(p.y) - 0.485, 0.010));
	float wheel = fract(angle * 12.0 - clock * 0.08);
	vec2 rune = vec2((wheel - 0.5) * 0.38, (r - 0.841) * 2.82);
	float sym = sline(seg_dist(rune, vec2(-0.082, 0.031), vec2(0.088, 0.026)), 0.010);
	sym = max(sym, sline(seg_dist(rune, vec2(-0.049, -0.067), vec2(0.055, 0.072)), 0.010));
	sym = max(sym, sline(seg_dist(rune, vec2(-0.059, 0.077), vec2(0.033, -0.014)), 0.009));
	sym = max(sym, sline(seg_dist(rune, vec2(0.024, -0.066), vec2(0.058, -0.067)), 0.010));
	float radial = smoothstep(0.49, 0.52, r) * (1.0 - smoothstep(0.75, 0.785, r)) * sline(sin(a * 6.0) * 0.87, 0.11);
	float detail = sym * 0.92 + radial * 0.54 + seal * 0.65 + notch * 0.72 + inside * 0.68 + outside * 0.88;
	float plume = exp(-r * r * 14.0) * 0.28;
	float sweep = 1.0 - smoothstep(head - 0.06, head + 0.02, angle);
	vec3 rgb = mix(tint, vec3(1.0, 0.93, 0.68), clamp(detail, 0.0, 1.0) * 0.36);

	ALBEDO = rgb * 1.25;
	ALPHA = clamp((detail + plume) * alpha * sweep, 0.0, 0.94);
}
