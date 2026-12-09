shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, specular_schlick_ggx;

uniform vec4 shallow_color : source_color = vec4(0.18, 0.56, 0.54, 0.90);
uniform vec4 deep_color : source_color = vec4(0.08, 0.28, 0.34, 0.96);
uniform vec4 foam_color : source_color = vec4(0.82, 0.95, 0.92, 0.85);
uniform float wave_speed = 0.55;
uniform float wave_scale = 3.2;

float hash(vec2 p) {
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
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
    vec2 uv1 = UV * wave_scale + vec2(TIME * wave_speed * 0.25, TIME * wave_speed * 0.12);
    vec2 uv2 = UV * (wave_scale * 1.65) - vec2(TIME * wave_speed * 0.18, TIME * wave_speed * 0.22);
    float n1 = noise(uv1);
    float n2 = noise(uv2);
    float caustic = smoothstep(0.58, 0.86, n1 * 0.55 + n2 * 0.45);

    // Subtle edge highlight near UV border
    float edge_dist = min(min(UV.x, 1.0 - UV.x), min(UV.y, 1.0 - UV.y));
    float shore = 1.0 - smoothstep(0.02, 0.12, edge_dist);

    vec3 base_col = mix(deep_color.rgb, shallow_color.rgb, clamp(n1 * 0.7 + shore * 0.5, 0.0, 1.0));
    base_col = mix(base_col, foam_color.rgb, caustic * 0.35 + shore * 0.42);

    ALBEDO = base_col;
    ROUGHNESS = 0.14;
    METALLIC = 0.10;
    SPECULAR = 0.75;
    EMISSION = foam_color.rgb * (caustic * 0.16);
    ALPHA = mix(deep_color.a, shallow_color.a, shore);
}
