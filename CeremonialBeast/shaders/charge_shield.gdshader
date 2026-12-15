shader_type canvas_item;
render_mode unshaded;

uniform float impact : hint_range(0.0, 1.0) = 0.0;

void fragment() {
    vec2 p = UV * 2.0 - 1.0;
    // Bow the leading edge outwards, keeping a tall shield in front of the beast.
    p.x += 0.22 * (1.0 - p.y * p.y);
    vec2 box = abs(p) - vec2(0.62, 0.84);
    float distance = length(max(box, vec2(0.0))) + min(max(box.x, box.y), 0.0) - 0.12;
    float inside = 1.0 - smoothstep(-0.01, 0.015, distance);
    float rim = exp(-abs(distance) * 65.0);
    float glow = exp(-abs(distance) * 18.0);

    vec2 grid = vec2(p.x * 4.5, p.y * 10.5);
    vec2 cell = vec2(1.0, 1.7320508);
    vec2 a = mod(grid, cell) - cell * 0.5;
    vec2 b = mod(grid - cell * 0.5, cell) - cell * 0.5;
    vec2 h = abs(dot(a, a) < dot(b, b) ? a : b);
    float hex_edge = max(h.x, dot(h, vec2(0.5, 0.8660254)));
    float honeycomb = smoothstep(0.43, 0.49, hex_edge);
    float scan = pow(max(0.0, 1.0 - abs(fract(UV.y - TIME * 0.35) - 0.5) * 8.0), 3.0);

    vec3 fill = mix(vec3(0.38, 0.72, 0.98), vec3(0.68, 0.87, 1.0), UV.x);
    vec3 tint = mix(fill, vec3(0.82, 0.95, 1.0), clamp(rim + impact * 0.7, 0.0, 1.0));
    float alpha = inside * (0.12 + honeycomb * 0.20 + scan * 0.12 + impact * 0.16)
        + rim * 0.76 + glow * 0.10;
    COLOR = vec4(tint, clamp(alpha, 0.0, 0.95)) * COLOR;
}
