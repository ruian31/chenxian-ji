shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, specular_schlick_ggx;

uniform vec4 water_color : source_color = vec4(0.32, 0.72, 0.80, 0.88);
uniform vec4 foam_color : source_color = vec4(0.94, 0.98, 1.00, 0.96);
uniform float flow_speed = 1.45;
uniform float streak_scale = 7.5;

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
    vec2 uv_fast = vec2(UV.x * streak_scale, UV.y * 2.2 - TIME * flow_speed);
    vec2 uv_slow = vec2(UV.x * (streak_scale * 0.55) + 1.7, UV.y * 1.4 - TIME * (flow_speed * 0.65));
    float s1 = noise(uv_fast);
    float s2 = noise(uv_slow);
    float streaks = smoothstep(0.34, 0.78, s1 * 0.65 + s2 * 0.35);

    // Bright crest foam at top & mist splash foam at bottom
    float top_foam = 1.0 - smoothstep(0.0, 0.16, UV.y);
    float bot_foam = smoothstep(0.76, 1.0, UV.y);
    float edge_fade = smoothstep(0.0, 0.12, UV.x) * (1.0 - smoothstep(0.88, 1.0, UV.x));

    float foam = clamp(streaks * 0.72 + top_foam * 0.65 + bot_foam * 0.85, 0.0, 1.0);
    vec3 col = mix(water_color.rgb, foam_color.rgb, foam);

    ALBEDO = col;
    ROUGHNESS = 0.18;
    METALLIC = 0.04;
    SPECULAR = 0.70;
    EMISSION = foam_color.rgb * (foam * 0.24 + bot_foam * 0.18);
    ALPHA = clamp(mix(water_color.a, foam_color.a, foam) * (0.45 + 0.55 * edge_fade), 0.0, 0.96);
}
