shader_type canvas_item;

uniform vec4 outline_color : source_color = vec4(1.0, 1.0, 1.0, 1.0);
uniform float outline_width : hint_range(0.0, 5.0, 0.5) = 1.0;

void fragment() {
	vec4 tex_color = texture(TEXTURE, UV);
	vec2 size = TEXTURE_PIXEL_SIZE * outline_width;

	// 4-way cardinal check keeps 1px–2px outlines sharp and even
	float outline = 0.0;
	outline = max(outline, texture(TEXTURE, UV + vec2(size.x, 0.0)).a);
	outline = max(outline, texture(TEXTURE, UV + vec2(-size.x, 0.0)).a);
	outline = max(outline, texture(TEXTURE, UV + vec2(0.0, size.y)).a);
	outline = max(outline, texture(TEXTURE, UV + vec2(0.0, -size.y)).a);

	// Blend outline only onto transparent areas outside the sprite
	COLOR = mix(tex_color, outline_color, outline * (1.0 - tex_color.a));
}
