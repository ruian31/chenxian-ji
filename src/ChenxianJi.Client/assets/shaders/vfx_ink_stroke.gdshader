shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_mix;

uniform vec3 tint : source_color = vec3(0.06, 0.10, 0.16);
uniform float clock = 0.0;
uniform float head = 1.0;
uniform float alpha = 0.72;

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

void fragment() {
	float u = UV.x;
	float v = UV.y;
	float n = vnoise(vec2(u * 23.0 - clock * 1.5, v * 9.0 + u * 2.6));
	float show = (1.0 - smoothstep(head - 0.026, head + 0.02, u))
		* smoothstep(0.0, 0.10, u)
		* (1.0 - smoothstep(0.90, 1.0, u));
	float edge = v + (n - 0.5) * 0.04;
	float fog = pow(max(0.0, 1.0 - abs(edge - 0.68) * 1.75), 1.9);
	float ink = fog * (n * 0.9 + 0.10) * smoothstep(0.08, 0.26, v) * (1.0 - smoothstep(0.92, 1.0, v));
	ALBEDO = mix(vec3(0.015, 0.026, 0.048), tint * 0.20, 0.30);
	ALPHA = clamp(ink * show * alpha, 0.0, 0.82);
}
