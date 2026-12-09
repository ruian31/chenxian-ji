shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_add;

uniform vec3 tint : source_color = vec3(1.0, 0.82, 0.42);
uniform float clock = 0.0;
uniform float head = 1.0;
uniform float alpha = 1.0;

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
	float tip = UV.y;
	float reveal = smoothstep(1.0 - head - 0.14, 1.0 - head, tip) * pow(max(0.0, sin(tip * 3.14159265)), 0.61);
	float n = vnoise(vec2(tip * 31.0, p.x * 7.5 + clock * 2.1));
	float center = 0.12 * p.y * p.y - 0.17 * p.y + (n - 0.46) * 0.039;
	float dx = p.x - center;
	float brush = sline(dx, 0.18 - 0.077 * tip) * smoothstep(0.16, 0.73, n);
	float vein = sline(dx + 0.04, 0.044);
	float accent = sline(dx - 0.10, 0.038) * smoothstep(0.19, 0.77, n);
	vec3 rgb = mix(tint, vec3(1.0, 0.96, 0.85), clamp(vein * 0.94, 0.0, 1.0));
	ALBEDO = rgb * 1.35;
	ALPHA = clamp((brush * 0.78 + vein * 0.95 + accent * 0.65) * reveal * alpha, 0.0, 0.96);
}
