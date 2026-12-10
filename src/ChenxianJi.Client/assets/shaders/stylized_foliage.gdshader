shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, specular_schlick_ggx;

uniform vec4 albedo_color : source_color = vec4(0.76, 0.56, 0.14, 1.0);
uniform vec4 tip_color : source_color = vec4(1.00, 0.88, 0.38, 1.0);
uniform float wind_strength = 0.08;
uniform float wind_speed = 2.2;

varying vec3 v_world_pos;

void vertex() {
    float h = clamp(VERTEX.y * 1.15, 0.0, 1.3);
    vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    v_world_pos = wp;
    // Rolling breeze wave across the rice paddies & meadows
    float gust = sin(TIME * wind_speed + wp.x * 0.24 + wp.z * 0.18) * 0.65
               + sin(TIME * (wind_speed * 1.7) + wp.x * 0.72 - wp.z * 0.54) * 0.35;
    VERTEX.x += gust * wind_strength * h;
    VERTEX.z += gust * wind_strength * 0.45 * h;
}

void fragment() {
    // Tip is at UV.y = 0, root is at UV.y = 1 -> 1.0 - UV.y smoothly brightens toward sunlit tips!
    float tip = clamp(1.0 - UV.y, 0.0, 1.0);
    // Subtle sunlit breeze wave brightness variation across fields
    float wave_tint = sin(v_world_pos.x * 0.14 + v_world_pos.z * 0.11 + TIME * 1.1) * 0.08;
    vec3 root_col = albedo_color.rgb * 0.72;
    vec3 mid_col = mix(root_col, tip_color.rgb, pow(tip, 0.72));
    ALBEDO = clamp(mid_col * (1.0 + wave_tint), vec3(0.0), vec3(1.2));
    ROUGHNESS = 0.78;
    METALLIC = 0.0;
    // Warm subsurface translucency so sunlight filters through golden rice ears & emerald leaves
    BACKLIGHT = tip_color.rgb * (0.38 * tip + 0.10);
}
