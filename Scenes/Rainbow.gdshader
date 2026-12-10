shader_type spatial;
render_mode unshaded, shadows_disabled, cull_disabled, depth_draw_never;

stencil_mode read, compare_not_equal, 1;

uniform float outline_thickness : hint_range(0.0, 0.5) = 0.05;
// Adjust Y to match half your model's height so it expands evenly in all directions
uniform vec3 center_offset = vec3(0.0, 1.0, 0.0);
uniform float rainbow_speed : hint_range(0.0, 10.0) = 2.0;
uniform float rainbow_frequency : hint_range(0.1, 10.0) = 1.5;
uniform float saturation : hint_range(0.0, 1.0) = 0.85;
uniform float brightness : hint_range(0.0, 2.0) = 1.0;

vec3 hsv2rgb(vec3 c) {
    vec4 K = vec4(1.0, 2.0 / 3.0, 1.0 / 3.0, 3.0);
    vec3 p = abs(fract(c.xxx + K.xyz) * 6.0 - K.www);
    return c.z * mix(K.xxx, clamp(p - K.xxx, 0.0, 1.0), c.y);
}

void vertex() {
    // Expand outward from the model's visual center instead of its feet
    vec3 dir = normalize(VERTEX - center_offset);
    VERTEX += dir * outline_thickness;
}

void fragment() {
    float wave = (SCREEN_UV.x + SCREEN_UV.y) * rainbow_frequency - (TIME * rainbow_speed);
    float hue = fract(wave);
    ALBEDO = hsv2rgb(vec3(hue, saturation, brightness));
}
