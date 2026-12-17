// A creature her light just struck (BlightView.Flash): laid over its own material, the whole of it tinted red, flat
// and matte, for a beat (hit_flash 1 → 0; red since 0.334.0, so a hit reads at a glance).
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_back, shadows_disabled, fog_disabled;

global uniform vec3 her_light;
instance uniform float hit_flash = 0.0;

void fragment() {
	ALBEDO = vec3(1.0, 0.12, 0.1);
	ALPHA = 0.7 * clamp(hit_flash, 0.0, 1.0);
}
