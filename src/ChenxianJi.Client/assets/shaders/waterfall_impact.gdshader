shader_type spatial;
render_mode blend_mix, depth_draw_never, unshaded;

uniform vec4 foam_color : source_color = vec4(0.83, 0.96, 0.98, 1.0);

void fragment() {
    vec2 p = (UV - vec2(0.50, 0.35)) * vec2(2.0, 2.4);
    float time = TIME;
    float wash = sin(p.x * 19.0 + p.y * 7.0 - time * 2.2) * 0.50;
    wash += sin(p.x * 34.0 - p.y * 21.0 + time * 2.6) * 0.27;
    wash += sin(p.x * 8.0 + p.y * 27.0 - time * 1.7) * 0.23;

    // A broad strip of bubbles at the point of impact, stretching out in the current.
    float impact = length(p * vec2(1.34, 3.05)) + wash * 0.17;
    float bubbles = (1.0 - smoothstep(0.24, 0.94, impact)) * (0.42 + 0.42 * smoothstep(-0.35, 0.65, wash));

    float radius = length(p * vec2(0.96, 1.05));
    float waves = 0.5 + 0.5 * cos(radius * 34.0 - time * 3.5 + wash * 0.55);
    float envelope = smoothstep(0.10, 0.32, radius) * (1.0 - smoothstep(0.46, 0.96, radius));
    float ripples = smoothstep(0.75, 0.99, waves) * envelope * smoothstep(-0.14, 0.18, p.y + p.x * 0.18) * 0.33;

    ALBEDO = foam_color.rgb;
    ALPHA = max(bubbles, ripples);
}
