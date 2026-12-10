shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never;

uniform vec4 core_color : source_color = vec4(1.0, 0.9, 0.5, 1.0);
uniform vec4 spark_color : source_color = vec4(1.0, 0.35, 0.05, 1.0);
uniform float emission_strength : hint_range(1.0, 20.0) = 6.0;

uniform float speed : hint_range(0.0, 10.0) = 3.0;
uniform float density : hint_range(1.0, 30.0) = 10.0;
uniform float spark_threshold : hint_range(0.5, 0.99) = 0.86;
uniform float core_size : hint_range(0.0, 1.0) = 0.35;
uniform float edge_fade : hint_range(0.5, 5.0) = 2.0;

varying vec3 local_pos;

// 3D Hash function for procedural sparks without UV seams
vec3 hash33(vec3 p) {
	p = vec3(
		dot(p, vec3(127.1, 311.7, 74.7)),
		dot(p, vec3(269.5, 183.3, 246.1)),
		dot(p, vec3(113.5, 271.9, 124.6))
	);
	return fract(sin(p) * 43758.5453123);
}

// 3D Value Noise
float noise3d(vec3 p) {
	vec3 i = floor(p);
	vec3 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);

	float n000 = fract(sin(dot(i + vec3(0.0, 0.0, 0.0), vec3(12.9898, 78.233, 37.719))) * 43758.5453);
	float n100 = fract(sin(dot(i + vec3(1.0, 0.0, 0.0), vec3(12.9898, 78.233, 37.719))) * 43758.5453);
	float n010 = fract(sin(dot(i + vec3(0.0, 1.0, 0.0), vec3(12.9898, 78.233, 37.719))) * 43758.5453);
	float n110 = fract(sin(dot(i + vec3(1.0, 1.0, 0.0), vec3(12.9898, 78.233, 37.719))) * 43758.5453);
	float n001 = fract(sin(dot(i + vec3(0.0, 0.0, 1.0), vec3(12.9898, 78.233, 37.719))) * 43758.5453);
	float n101 = fract(sin(dot(i + vec3(1.0, 0.0, 1.0), vec3(12.9898, 78.233, 37.719))) * 43758.5453);
	float n011 = fract(sin(dot(i + vec3(0.0, 1.0, 1.0), vec3(12.9898, 78.233, 37.719))) * 43758.5453);
	float n111 = fract(sin(dot(i + vec3(1.0, 1.0, 1.0), vec3(12.9898, 78.233, 37.719))) * 43758.5453);

	float nx00 = mix(n000, n100, f.x);
	float nx10 = mix(n010, n110, f.x);
	float nx01 = mix(n001, n101, f.x);
	float nx11 = mix(n011, n111, f.x);

	float nxy0 = mix(nx00, nx10, f.y);
	float nxy1 = mix(nx01, nx11, f.y);

	return mix(nxy0, nxy1, f.z);
}

void vertex() {
	local_pos = VERTEX;
}

void fragment() {
	float t = TIME * speed;
	vec3 dir = normalize(local_pos);

	// Outward radial motion + turbulent swirl
	vec3 flow_coord = dir * density - dir * t;
	flow_coord += vec3(
		sin(t * 0.7 + local_pos.y * 4.0),
		cos(t * 0.8 + local_pos.z * 4.0),
		sin(t * 0.6 + local_pos.x * 4.0)
	) * 0.6;

	// Layer two noise octaves to isolate sharp, bright spark flecks
	float n1 = noise3d(flow_coord);
	float n2 = noise3d(flow_coord * 2.1 + vec3(t * 0.5));
	float combined = n1 * 0.65 + n2 * 0.35;

	float sparks = smoothstep(spark_threshold, 1.0, combined);

	// Fresnel calculation: bright center, soft transparent edges
	float fresnel = clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0);
	float radial_mask = pow(fresnel, edge_fade);
	float center_core = smoothstep(1.0 - core_size, 1.0, fresnel);

	// Combine hot core and outward sparks
	float intensity = (sparks * radial_mask) + (center_core * 0.85);
	vec3 final_color = mix(spark_color.rgb, core_color.rgb, clamp(center_core + sparks * 0.5, 0.0, 1.0));

	ALBEDO = final_color * emission_strength;
	ALPHA = clamp(intensity, 0.0, 1.0);
}
