// A creature her light just struck (BlightView.Flash): laid over its own material, the whole of it filled with her
// light's colour, flat and matte, for a beat (hit_flash 1 → 0).
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_back, shadows_disabled, fog_disabled;

global uniform vec3 her_light;
instance uniform float hit_flash = 0.0;

void fragment() {
	ALBEDO = her_light;
	ALPHA = clamp(hit_flash, 0.0, 1.0);
}
