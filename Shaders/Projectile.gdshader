shader_type spatial;
render_mode blend_add, unshaded, cull_disabled, depth_draw_never;

uniform vec4 core_color : source_color = vec4(1.0, 0.9, 0.7, 1.0);
uniform vec4 trail_color : source_color = vec4(1.0, 0.3, 0.05, 1.0);
uniform float speed = 15.0;
uniform float pixel_density = 8.0; // Pixels per 1.0 unit of box space
uniform float color_steps = 4.0;    // Quantizes gradients into crisp retro bands

varying vec3 v_local_pos;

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

void vertex() {
    // Pass raw local vertex coordinates directly (expects a 1 x 1 x 2 BoxMesh)
    v_local_pos = VERTEX;
}

void fragment() {
    // 1. SNAP TO 3D PIXEL GRID
    // Quantizes the 1x1x2 volume into discrete voxel-like surface pixels
    vec3 p = (floor(v_local_pos * pixel_density) + 0.5) / pixel_density;
    
    // 2. REMAP COORDINATES FOR A 1 x 1 x 2 BOX
    // X and Y span -0.5 to 0.5 -> normalize radial distance so 0.5 = 1.0
    vec2 uv_xy = p.xy * 2.0; 
    float dist_from_center = length(uv_xy);
    
    // Z spans -1.0 (head tip) to +1.0 (tail end) -> remap to 0.0 (tail) to 1.0 (head)
    float progress = clamp((-p.z + 1.0) * 0.5, 0.0, 1.0);
    
    // 3. THE HEAD (Bright core at -Z tip)
    float head_dist_from_tip = 1.0 - progress;
    vec2 head_uv = vec2(dist_from_center, head_dist_from_tip * 2.0);
    float head_mask = smoothstep(0.65, 0.0, length(head_uv));
    
    // 4. THE TRAIL (Stepped scrolling noise)
    float angle = atan(uv_xy.y, uv_xy.x);
    // Snap time to pixel steps so animation ticks like sprite frames
    float stepped_time = floor(TIME * speed * 2.0) / 2.0;
    float n = noise(vec2(angle * 2.0, progress * 8.0 - stepped_time));
    
    float trail_taper = smoothstep(0.0, 0.85, progress);
    float trail_width = mix(0.15, 0.95, progress);
    float trail_mask = smoothstep(trail_width, 0.0, dist_from_center) * trail_taper * (0.5 + 0.5 * n);
    
    // 5. PIXEL SPARKS (Single-pixel blocks instead of soft circles)
    vec2 spark_grid = vec2(floor(angle * 3.0), floor(progress * 16.0 - stepped_time * 1.4));
    float rnd = hash(spark_grid);
    float spark = 0.0;
    // Check if spark is active and within the outer shell of the box
    if (rnd > 0.86 && dist_from_center < 0.95 && dist_from_center > 0.25) {
        float blink = step(0.0, sin(TIME * 20.0 + rnd * 6.28));
        spark = trail_taper * blink;
    }
    
    // 6. COMBINE & POSTERIZE (Quantize smooth gradients into pixel-art color bands)
    float raw_intensity = clamp(head_mask * 2.0 + trail_mask + spark * 1.5, 0.0, 2.5);
    float stepped_intensity = floor(raw_intensity * color_steps) / color_steps;
    
    float color_mix = floor(clamp(head_mask + spark, 0.0, 1.0) * color_steps) / color_steps;
    vec3 final_color = mix(trail_color.rgb, core_color.rgb, color_mix);
    
    // Discard empty pixels cleanly
    if (stepped_intensity <= 0.01) {
        discard;
    }
    
    ALBEDO = final_color * stepped_intensity;
    ALPHA = clamp(stepped_intensity, 0.0, 1.0);
}