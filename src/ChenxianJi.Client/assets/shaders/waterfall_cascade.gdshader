shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, unshaded;

uniform vec4 water_color : source_color = vec4(0.24, 0.63, 0.71, 1.0);
uniform vec4 foam_color : source_color = vec4(0.87, 0.97, 0.99, 1.0);
const float FLOW_SPEED = 1.65;
const float STREAK_SCALE = 8.5;

float hash(vec2 p) {
    vec3 q = fract(p.xyx * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return fract((q.x + q.y) * q.z);
}

float noise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = hash(i);
    float b = hash(i + vec2(1.0, 0.0));
    float c = hash(i + vec2(0.0, 1.0));
    float d = hash(i + vec2(1.0, 1.0));
    return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

void fragment() {
    float time = TIME * FLOW_SPEED;
    float bend = sin(UV.y * 11.0 - time * 0.85) * 0.024;
    float u = UV.x + bend;
    float current = noise(vec2(u * STREAK_SCALE, UV.y * 3.1 - time * 0.92));
    float threads = noise(vec2(u * STREAK_SCALE * 3.6, UV.y * 9.0 - time * 2.5));
    float streaks = smoothstep(0.30, 0.86, current * 0.74 + threads * 0.36);

    float churn = smoothstep(0.70, 0.96, UV.y) * (0.24 + threads * 0.22);
    float sheen = pow(1.0 - abs(dot(normalize(NORMAL), VIEW)), 2.0) * 0.14;
    float froth = clamp(0.14 + streaks * 0.70 + churn + sheen, 0.0, 1.0);
    ALBEDO = mix(water_color.rgb, foam_color.rgb, froth);

    float side = min(UV.x, 1.0 - UV.x) + (current - 0.5) * 0.12;
    float edges = smoothstep(0.015, 0.19, side);
    float ends = smoothstep(0.0, 0.11, UV.y) * (1.0 - smoothstep(0.94, 1.0, UV.y));
    ALPHA = (0.68 + froth * 0.30) * edges * ends;
}
