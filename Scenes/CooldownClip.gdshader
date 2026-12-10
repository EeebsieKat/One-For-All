shader_type canvas_item;

uniform sampler2D bg_tex : filter_nearest;
uniform sampler2D icon_tex : filter_nearest;

uniform vec4 bg_uv_rect = vec4(0.0, 0.0, 1.0, 1.0);
uniform vec4 icon_uv_rect = vec4(0.0, 0.0, 1.0, 1.0);

uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float sweep_scale : hint_range(0.5, 2.5) = 1.35;
uniform vec4 fill_color : source_color = vec4(0.0, 0.0, 0.0, 0.65);

float sample_rect_alpha(sampler2D tex, vec2 uv, vec4 rect) {
	vec2 size = max(rect.zw, vec2(0.0001));
	vec2 local_uv = (uv - rect.xy) / size;
	if (local_uv.x < 0.0 || local_uv.x > 1.0 || local_uv.y < 0.0 || local_uv.y > 1.0) {
		return 0.0;
	}
	return texture(tex, local_uv).a;
}

void fragment() {
	float bg_alpha = sample_rect_alpha(bg_tex, UV, bg_uv_rect);
	float icon_alpha = sample_rect_alpha(icon_tex, UV, icon_uv_rect);
	float combined_mask = max(bg_alpha, icon_alpha);

	if (combined_mask <= 0.01 || progress <= 0.001) {
		discard;
	}

	vec2 centered = (UV - vec2(0.5)) * 2.0;
	float angle = atan(centered.x, -centered.y);
	if (angle < 0.0) {
		angle += 6.2831853;
	}
	float normalized_angle = angle / 6.2831853;

	float radius = length(centered) / sweep_scale;
	if (radius > 1.0 || normalized_angle > progress) {
		discard;
	}

	COLOR = vec4(fill_color.rgb, fill_color.a * combined_mask);
}