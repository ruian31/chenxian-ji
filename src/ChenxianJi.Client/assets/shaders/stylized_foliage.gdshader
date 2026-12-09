shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled;

uniform vec4 albedo_color : source_color = vec4(0.88, 0.72, 0.28, 1.0);
uniform vec4 tip_color : source_color = vec4(0.98, 0.86, 0.46, 1.0);
uniform float wind_strength = 0.08;
uniform float wind_speed = 2.1;

void vertex() {
    float h = clamp(VERTEX.y + 0.4, 0.0, 1.2);
    vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    float sway = sin(TIME * wind_speed + wp.x * 0.9 + wp.z * 0.7) * wind_strength * h;
    VERTEX.x += sway;
    VERTEX.z += sway * 0.5;
}

void fragment() {
    float t = clamp(UV.y, 0.0, 1.0);
    ALBEDO = mix(albedo_color.rgb, tip_color.rgb, t * 0.75);
    ROUGHNESS = 0.82;
}
