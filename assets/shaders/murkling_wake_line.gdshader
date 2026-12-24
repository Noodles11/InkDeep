// A faceted murkling's outline (BlightView.DrawWakeLines): its whole silhouette, traced on the screen in the
// ripples' red, while her light rouses it and as it turns alert (the vertex colour's alpha says how strong).
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

#include "res://assets/shaders/murkling_wake.gdshaderinc"

void vertex() {
	POSITION = vec4(VERTEX, 1.0);
}

void fragment() {
	ALBEDO = murkling_alert_red;
	ALPHA = COLOR.a;
}
