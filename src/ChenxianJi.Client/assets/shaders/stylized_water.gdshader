shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, specular_schlick_ggx;

uniform sampler2D depth_tex : hint_depth_texture, filter_linear_mipmap;
uniform sampler2D screen_tex : hint_screen_texture, filter_linear_mipmap;

uniform vec4 shallow_color : source_color = vec4(0.14, 0.62, 0.62, 0.72);
uniform vec4 deep_color : source_color = vec4(0.03, 0.24, 0.38, 0.96);
uniform vec4 foam_color : source_color = vec4(0.92, 0.98, 1.00, 0.95);
uniform float wave_speed = 0.48;
uniform float wave_scale = 3.2;

varying vec3 v_world_pos;

float hash(vec2 p) {
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453123);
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

float fbm(vec2 p) {
    float v = 0.0;
    float a = 0.5;
    for (int i = 0; i < 3; i++) {
        v += a * noise(p);
        p *= 2.05;
        a *= 0.5;
    }
    return v;
}

void vertex() {
    v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    float wave = sin(v_world_pos.x * 0.45 + TIME * 1.4) * cos(v_world_pos.z * 0.40 - TIME * 1.1) * 0.025;
    VERTEX.y += wave;
}

void fragment() {
    // World-space animated water coordinates (consistent across huge lakes & narrow creeks!)
    vec2 wp = v_world_pos.xz * 0.16;
    vec2 uv1 = wp * 1.15 + vec2(-TIME * wave_speed * 0.32, TIME * wave_speed * 0.22);
    vec2 uv2 = wp * 2.10 + vec2(TIME * wave_speed * 0.18, TIME * wave_speed * 0.36);

    float n1 = fbm(uv1);
    float n2 = fbm(uv2);
    float combined = n1 * 0.55 + n2 * 0.45;

    // Exact view-space water depth (works identically in Orthogonal & Perspective projections!)
    float raw_depth = texture(depth_tex, SCREEN_UV).r;
    vec4 ndc_bg = vec4(SCREEN_UV * 2.0 - 1.0, raw_depth, 1.0);
    vec4 view_bg = INV_PROJECTION_MATRIX * ndc_bg;
    view_bg.xyz /= view_bg.w;

    float water_depth = max(0.0, VERTEX.z - view_bg.z);
    float depth_t = clamp(1.0 - exp(-water_depth * 0.85), 0.0, 1.0);

    // Subtle refracted underwater riverbed peek in shallow water
    vec2 refract_off = (vec2(n1, n2) - 0.5) * 0.006 * (1.0 - depth_t * 0.6);
    vec3 bg_col = texture(screen_tex, clamp(SCREEN_UV + refract_off, vec2(0.002), vec2(0.998))).rgb;

    // Crisp sun caustics & sparkles on wave crests
    float caustic = smoothstep(0.60, 0.84, combined);
    float sparkle = smoothstep(0.76, 0.90, n1 * n2 * 2.1);

    // Depth-driven animated shoreline foam hugging EVERY curved bank, island, pier & bridge pier!
    float shore_band = 1.0 - smoothstep(0.0, 0.62, water_depth);
    float ripple_wave = sin(water_depth * 14.0 - TIME * 2.6 + n1 * 5.0) * 0.5 + 0.5;
    float shore_foam = clamp(
        (1.0 - smoothstep(0.0, 0.24, water_depth)) * 0.92 +
        shore_band * smoothstep(0.55, 0.85, ripple_wave * 0.65 + n2 * 0.55) * 0.65,
        0.0, 1.0
    );

    // Fresnel sky reflection
    float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
    vec3 sky_refl = vec3(0.58, 0.82, 0.96);

    vec3 water_tint = mix(shallow_color.rgb, deep_color.rgb, depth_t);
    water_tint = mix(water_tint, sky_refl, fresnel * 0.34);
    water_tint += vec3(0.20, 0.32, 0.30) * caustic * 0.42;

    // Blend refracted shallow seabed with water volume
    float water_opacity = clamp(mix(0.32, 0.95, depth_t), 0.0, 1.0);
    vec3 final_col = mix(bg_col * vec3(0.74, 0.94, 0.92), water_tint, water_opacity);
    final_col = mix(final_col, foam_color.rgb, shore_foam * 0.86);

    // Perturb normal for shimmering sunlit ripples
    float eps = 0.08;
    float nx = (noise(uv1 + vec2(eps, 0.0)) - noise(uv1 - vec2(eps, 0.0))) * 0.35;
    float nz = (noise(uv2 + vec2(0.0, eps)) - noise(uv2 - vec2(0.0, eps))) * 0.35;
    NORMAL = normalize(NORMAL + vec3(nx, 0.0, nz));

    ALBEDO = final_col;
    ROUGHNESS = mix(0.09, 0.36, shore_foam);
    METALLIC = 0.06;
    SPECULAR = 0.82;
    EMISSION = foam_color.rgb * (sparkle * 0.48 + shore_foam * 0.12 + caustic * 0.08);
    ALPHA = 1.0;
}
