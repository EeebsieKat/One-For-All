shader_type spatial;
// blend_add with black (0,0,0) leaves the model's texture underneath 100% untouched
// while still writing '1' to the stencil buffer
render_mode unshaded, depth_draw_never, blend_add;

stencil_mode write, compare_always, 1;

void fragment() {
    ALBEDO = vec3(0.0);
}
