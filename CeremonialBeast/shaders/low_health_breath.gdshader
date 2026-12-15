shader_type canvas_item;
render_mode unshaded;

float puff(vec2 uv, float age, float drift) {
    float t = clamp(age, 0.0, 1.0);
    vec2 center = vec2(0.075 + 0.65 * t, 0.78 - (0.25 + drift) * t);
    vec2 q = (uv - center) / vec2(0.10 + 0.17 * t, 0.065 + 0.23 * t);
    // Soft lobes spread and separate as the cloud rises.
    q.y += 0.14 * sin(q.x * 4.0 + t * 5.0) * (0.35 + t);
    vec2 top = q - vec2(0.30, -0.42) * t;
    vec2 trail = q - vec2(-0.56, 0.25) * t;
    float mist = max(exp(-2.1 * dot(q, q)), exp(-2.8 * dot(top, top)) * 0.75);
    mist = max(mist, exp(-2.7 * dot(trail, trail)) * 0.55);
    return mist * smoothstep(0.0, 0.12, t) * (1.0 - smoothstep(0.34, 1.0, t));
}

void fragment() {
    float seconds = mod(TIME, 1.15);
    float front = puff(UV, seconds / 0.80, 0.05);
    float back = puff(UV, (seconds - 0.12) / 0.64, -0.09);
    float edge = smoothstep(0.0, 0.055, UV.x) * (1.0 - smoothstep(0.92, 1.0, UV.x));
    edge *= smoothstep(0.0, 0.08, UV.y) * (1.0 - smoothstep(0.92, 1.0, UV.y));
    float alpha = (1.0 - (1.0 - front * 0.70) * (1.0 - back * 0.42)) * edge;
    COLOR = vec4(vec3(0.96, 0.985, 1.0), alpha) * COLOR;
}
