shader_type canvas_item;
render_mode unshaded;

void fragment() {
    vec2 p = UV * 2.0 - 1.0;
    float radius = length(p);
    float angle = atan(p.y, p.x);
    float breath = 0.8 + 0.2 * sin(TIME * 1.4);
    float outer = exp(-abs(radius - 0.84) * 105.0);
    float inner = exp(-abs(radius - 0.67) * 90.0);
    float arcs = smoothstep(-0.25, 0.05, sin(angle * 6.0 + TIME * 0.16));
    float marks = pow(max(0.0, cos(angle * 12.0)), 22.0)
        * smoothstep(0.69, 0.72, radius) * (1.0 - smoothstep(0.79, 0.82, radius));
    float haze = exp(-radius * radius * 5.0) * 0.055;
    float alpha = (outer * 0.31 + inner * arcs * 0.20 + marks * 0.24 + haze) * breath;
    alpha *= 1.0 - smoothstep(0.94, 1.0, radius);
    COLOR = vec4(vec3(0.46, 0.86, 0.95), alpha) * COLOR;
}
