shader_type spatial;
render_mode blend_add, depth_draw_never, cull_disabled, unshaded;

uniform vec4 glow_color : source_color = vec4(1.0, 0.76, 0.38, 0.42);

void fragment() {
    float d = length(UV - vec2(0.5)) * 2.0;
    float falloff = smoothstep(1.0, 0.0, d);
    float flicker = 0.94 + 0.06 * sin(TIME * 3.1 + UV.x * 4.0);
    ALBEDO = glow_color.rgb * flicker;
    ALPHA = falloff * falloff * glow_color.a;
}
