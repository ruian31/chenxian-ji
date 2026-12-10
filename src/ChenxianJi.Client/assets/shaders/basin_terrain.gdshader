shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, specular_schlick_ggx;

uniform sampler2D grass_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grass_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D road_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D road_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D stone_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D stone_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D cliff_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D cliff_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;

varying vec3 v_world_pos;
varying vec3 v_world_norm;

float hash2(vec2 p) {
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

float noise2(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(
        mix(hash2(i), hash2(i + vec2(1.0, 0.0)), f.x),
        mix(hash2(i + vec2(0.0, 1.0)), hash2(i + vec2(1.0, 1.0)), f.x),
        f.y
    );
}

void vertex() {
    v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    v_world_norm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
    vec2 uv_grass = v_world_pos.xz * 0.14;
    vec2 uv_road  = v_world_pos.xz * 0.18;
    vec2 uv_stone = v_world_pos.xz * 0.15;
    vec2 uv_cliff = v_world_pos.xz * 0.10 + vec2(v_world_pos.y * 0.12, 0.0);

    // Macro organic variation so large grass & rock regions never look tiled or plastic
    float macro = noise2(v_world_pos.xz * 0.045) * 0.6 + noise2(v_world_pos.xz * 0.11) * 0.4;

    vec3 col_grass = texture(grass_albedo, uv_grass).rgb * mix(vec3(0.68, 0.84, 0.50), vec3(0.86, 0.98, 0.62), macro);
    vec3 col_road  = texture(road_albedo, uv_road).rgb * vec3(0.92, 0.84, 0.70);
    vec3 col_sand  = texture(road_albedo, uv_road * 1.25).rgb * vec3(0.76, 0.72, 0.56);
    vec3 col_stone = texture(stone_albedo, uv_stone).rgb * vec3(0.80, 0.79, 0.74);
    vec3 col_cliff = texture(cliff_albedo, uv_cliff).rgb * mix(vec3(0.56, 0.60, 0.58), vec3(0.74, 0.78, 0.74), macro);

    vec3 n_grass = texture(grass_normal, uv_grass).rgb;
    vec3 n_road  = texture(road_normal, uv_road).rgb;
    vec3 n_stone = texture(stone_normal, uv_stone).rgb;
    vec3 n_cliff = texture(cliff_normal, uv_cliff).rgb;

    // Vertex COLOR encodes: R=Curved Earth Road, G=Meadow Grass, B=Shore/Riverbed Sand, A=Stone Court
    float w_road  = COLOR.r;
    float w_grass = COLOR.g;
    float w_sand  = COLOR.b;
    float w_stone = COLOR.a;
    float w_sum   = max(0.001, w_road + w_grass + w_sand + w_stone);
    w_road /= w_sum; w_grass /= w_sum; w_sand /= w_sum; w_stone /= w_sum;

    vec3 albedo = col_road * w_road + col_grass * w_grass + col_sand * w_sand + col_stone * w_stone;
    vec3 nmap   = n_road * w_road + n_grass * w_grass + n_road * w_sand + n_stone * w_stone;

    // Automatically blend rugged granite cliff rock on steep mountain slopes & high peaks
    float slope = 1.0 - clamp(v_world_norm.y, 0.0, 1.0);
    float cliff_mask = clamp(smoothstep(0.18, 0.44, slope) + smoothstep(6.5, 13.0, v_world_pos.y) * 0.65, 0.0, 1.0);
    albedo = mix(albedo, col_cliff, cliff_mask);
    nmap   = mix(nmap, n_cliff, cliff_mask);

    // Subtle deep riverbed darkening below water level
    float submerge = smoothstep(-0.20, -1.35, v_world_pos.y);
    albedo = mix(albedo, vec3(0.14, 0.28, 0.26), submerge * 0.72);

    ALBEDO = albedo;
    NORMAL_MAP = nmap;
    NORMAL_MAP_DEPTH = 0.85;
    ROUGHNESS = mix(0.88, 0.94, w_grass + cliff_mask * 0.5);
    METALLIC = 0.0;
}
