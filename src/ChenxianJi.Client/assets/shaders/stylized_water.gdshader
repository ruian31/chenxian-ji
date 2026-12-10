shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, specular_schlick_ggx;

uniform sampler2D depth_tex : hint_depth_texture, filter_linear_mipmap;
uniform sampler2D screen_tex : hint_screen_texture, filter_linear_mipmap;

uniform vec4 shallow_color : source_color = vec4(0.14, 0.60, 0.56, 0.76);
uniform vec4 deep_color : source_color = vec4(0.03, 0.24, 0.38, 0.96);
uniform vec4 foam_color : source_color = vec4(0.92, 0.98, 1.00, 0.92);
uniform float wave_speed = 0.46;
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
        p *= 2.08;
        a *= 0.5;
    }
    return v;
}

void vertex() {
    v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    float wave = sin(v_world_pos.x * 0.42 + TIME * 1.35) * cos(v_world_pos.z * 0.38 - TIME * 1.05) * 0.022;
    VERTEX.y += wave;
}

void fragment() {
    // Smooth world-space dual-scrolling wave ripples
    vec2 wp = v_world_pos.xz * 0.19;
    vec2 uv1 = wp * 1.20 + vec2(-TIME * wave_speed * 0.28, TIME * wave_speed * 0.20);
    vec2 uv2 = wp * 2.25 + vec2(TIME * wave_speed * 0.16, TIME * wave_speed * 0.32);

    float n1 = fbm(uv1);
    float n2 = fbm(uv2);
    float combined = n1 * 0.55 + n2 * 0.45;

    // Exact view-space depth (compatible with both Orthogonal & Perspective cameras!)
    float raw_depth = texture(depth_tex, SCREEN_UV).r;
    vec4 ndc_bg = vec4(SCREEN_UV * 2.0 - 1.0, raw_depth, 1.0);
    vec4 view_bg = INV_PROJECTION_MATRIX * ndc_bg;
    view_bg.xyz /= view_bg.w;

    float water_depth = max(0.0, VERTEX.z - view_bg.z);
    float depth_t = clamp(1.0 - exp(-water_depth * 0.72), 0.0, 1.0);

    // Subtle refracted seabed visible in crystal-clear shallows
    vec2 refract_off = (vec2(n1, n2) - 0.5) * 0.005 * (1.0 - depth_t * 0.65);
    vec3 bg_col = texture(screen_tex, clamp(SCREEN_UV + refract_off, vec2(0.002), vec2(0.998))).rgb;

    // Soft feathered lacy shoreline foam (ZERO harsh white blotches!)
    float contact_edge = (1.0 - smoothstep(0.0, 0.14, water_depth)) * (0.45 + 0.55 * n2);
    float soft_band = (1.0 - smoothstep(0.05, 0.52, water_depth));
    float ripple_ring = sin(water_depth * 13.0 - TIME * 2.2 + n1 * 4.2) * 0.5 + 0.5;
    float lacy_foam = soft_band * smoothstep(0.45, 0.85, ripple_ring * 0.62 + n2 * 0.58) * 0.48;
    float shore_foam = clamp(contact_edge * 0.68 + lacy_foam, 0.0, 0.80);

    // Subtle sunlit underwater caustics & delicate specular glints
    float caustic = smoothstep(0.56, 0.82, combined) * (1.0 - depth_t * 0.55);
    float glint = pow(clamp(n1 * n2 * 1.65, 0.0, 1.0), 6.0);

    // Rich 3-tone jade -> turquoise -> deep cerulean water gradient
    vec3 mid_jade = vec3(0.07, 0.44, 0.52);
    vec3 water_tint = depth_t < 0.45
        ? mix(shallow_color.rgb, mid_jade, depth_t / 0.45)
        : mix(mid_jade, deep_color.rgb, (depth_t - 0.45) / 0.55);

    // Sky Fresnel reflection
    float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.2);
    water_tint = mix(water_tint, vec3(0.54, 0.78, 0.94), fresnel * 0.36);
    water_tint += vec3(0.18, 0.34, 0.32) * caustic * 0.38;

    float water_opacity = clamp(mix(0.26, 0.94, depth_t), 0.0, 1.0);
    vec3 final_col = mix(bg_col * vec3(0.76, 0.95, 0.92), water_tint, water_opacity);
    final_col = mix(final_col, foam_color.rgb, shore_foam);

    // Smooth wave normal perturbation for crisp liquid specular highlights
    float eps = 0.09;
    float nx = (noise(uv1 + vec2(eps, 0.0)) - noise(uv1 - vec2(eps, 0.0))) * 0.42;
    float nz = (noise(uv2 + vec2(0.0, eps)) - noise(uv2 - vec2(0.0, eps))) * 0.42;
    NORMAL = normalize(NORMAL + vec3(nx, 0.0, nz));

    ALBEDO = final_col;
    ROUGHNESS = mix(0.08, 0.34, shore_foam);
    METALLIC = 0.08;
    SPECULAR = 0.86;
    EMISSION = foam_color.rgb * (glint * 0.38 + caustic * 0.06);
    ALPHA = 1.0;
}
