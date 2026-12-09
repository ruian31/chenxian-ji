shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_add;

uniform vec3 tint : source_color = vec3(0.48, 0.88, 1.0);
uniform float clock = 0.0;
uniform float head = 1.0;
uniform float alpha = 1.0;
uniform int mode = 1; // 1 = sword energy ribbon, 2 = roaring flame ribbon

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

float stroke_line(float x, float w) {
	return 1.0 - smoothstep(w, w * 1.85, abs(x));
}

void fragment() {
	float u = UV.x;
	float v = UV.y;
	float n = vnoise(vec2(u * 23.0 - clock * 1.5, v * 9.0 + u * 2.6));
	float grain = vnoise(vec2(u * 90.0 + clock * 8.0, v * 8.0));
	float show = (1.0 - smoothstep(head - 0.026, head + 0.02, u))
		* smoothstep(0.0, 0.11, u)
		* (1.0 - smoothstep(0.91, 1.0, u));

	if (mode == 2) {
		float flame = vnoise(vec2(u * 11.0 - clock * 3.6, v * 2.8 + clock * 0.63)) * 0.67
			+ vnoise(vec2(u * 35.0 - clock * 8.0, v * 6.0)) * 0.33;
		float env = pow(max(0.0, sin(v * 3.14159265)), 0.88);
		float tongues = smoothstep(0.23, 0.66, flame) * env;
		float heat = smoothstep(0.49, 0.86, flame) * pow(max(0.0, sin(v * 3.14159265)), 1.8);
		vec3 flame_col = mix(tint, vec3(1.0, 0.78, 0.34), heat * 0.86);
		ALBEDO = flame_col * 1.35;
		ALPHA = clamp(show * alpha * (tongues * 0.88 + heat * 0.28), 0.0, 1.0);
	} else {
		float edge = v + (n - 0.5) * 0.038;
		float core = stroke_line(edge - 0.885, 0.042);
		float fog = pow(max(0.0, 1.0 - abs(edge - 0.68) * 1.75), 2.1);
		float strands = stroke_line(sin(edge * 37.0 + u * 8.0 + n * 0.7), 0.24)
			* smoothstep(0.16, 0.87, v) * smoothstep(0.21, 0.73, grain);
		float shine = exp(-pow((u - head + 0.063) * 12.0, 2.0)) * 0.72 + 0.28;
		vec3 energy = mix(tint, vec3(0.95, 0.99, 1.0), core * 0.88 + strands * 0.08);
		float light = (fog * 0.38 + (strands * 0.44 + core * 0.86) * (0.72 + 0.28 * shine)) * mix(0.48, 1.0, n);
		ALBEDO = energy * 1.25;
		ALPHA = clamp(light * show * alpha, 0.0, 1.0);
	}
}
