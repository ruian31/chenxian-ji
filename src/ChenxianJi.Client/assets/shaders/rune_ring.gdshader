shader_type spatial;
render_mode blend_add, depth_draw_never, cull_disabled, unshaded;

uniform vec4 ring_color : source_color = vec4(0.95, 0.82, 0.44, 1.0);
uniform float speed = 0.45;
uniform float inner_radius = 0.34;
uniform float outer_radius = 0.48;

void fragment() {
    vec2 p = UV - vec2(0.5);
    float r = length(p);
    float ang = atan(p.y, p.x);

    float outer_band = smoothstep(outer_radius, outer_radius - 0.025, r) * smoothstep(outer_radius - 0.055, outer_radius - 0.025, r);
    float inner_band = smoothstep(inner_radius, inner_radius - 0.018, r) * smoothstep(inner_radius - 0.036, inner_radius - 0.018, r);

    // Subtle rotating Xianxia dash ticks between rings
    float rot_ang = ang + TIME * speed;
    float dashes = smoothstep(0.25, 0.7, sin(rot_ang * 12.0));
    float mid_band = smoothstep(outer_radius - 0.03, outer_radius - 0.05, r) * smoothstep(inner_radius + 0.01, inner_radius + 0.03, r);

    float soft_fill = smoothstep(outer_radius, 0.0, r) * 0.11;
    float pulse = 0.82 + 0.18 * sin(TIME * 2.4);

    float alpha = (outer_band * 0.85 + inner_band * 0.55 + mid_band * dashes * 0.32 + soft_fill) * pulse;
    ALBEDO = ring_color.rgb * 1.4;
    ALPHA = clamp(alpha * ring_color.a, 0.0, 0.92);
}
