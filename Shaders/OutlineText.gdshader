shader_type canvas_item;

uniform sampler2D screen_texture : hint_screen_texture, filter_linear_mipmap;
uniform vec4 outline_color : source_color = vec4(0.0, 0.0, 0.0, 1.0);
uniform float outline_width : hint_range(0.0, 10.0, 0.5) = 2.0;

void fragment() {
    vec4 text_color = COLOR;
    vec2 pixel_size = SCREEN_PIXEL_SIZE * outline_width;
    
    // Sample 8 directions around the current pixel in screen space
    float max_alpha = 0.0;
    for (float x = -1.0; x <= 1.0; x += 1.0) {
        for (float y = -1.0; y <= 1.0; y += 1.0) {
            if (x == 0.0 && y == 0.0) continue;
            vec2 offset = vec2(x, y) * pixel_size;
            // Note: This samples the screen; ensure the text is isolated or on a transparent CanvasLayer
            max_alpha = max(max_alpha, texture(TEXTURE, UV + offset * (TEXTURE_PIXEL_SIZE / SCREEN_PIXEL_SIZE)).a);
        }
    }
    
    // Blend the outline behind the original glyph
    vec4 final_outline = vec4(outline_color.rgb, outline_color.a * max_alpha);
    COLOR = mix(final_outline, text_color, text_color.a);
}
