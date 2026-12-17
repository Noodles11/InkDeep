// A faceted murkling's outline (BlightView.DrawWakeLines): its whole silhouette, traced on the screen, gold while her
// light rouses it, or in the ripples' red as it turns alert (0.242.0; the vertex colour's red says which, its alpha how strong).
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

#include "res://assets/shaders/murkling_wake.gdshaderinc"

void vertex() {
	POSITION = vec4(VERTEX, 1.0);
}

void fragment() {
	ALBEDO = mix(murkling_wake_gold, murkling_alert_red, COLOR.r);
	ALPHA = COLOR.a;
}
