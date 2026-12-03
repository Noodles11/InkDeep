// A ruby murkling's shell: black, light-drinking, with a faint line of the reef border's hue round its silhouette. It
// bends and flexes (its wind-up, its dash: the mesh's own squash and stretch). Its core is not drawn here (0.153.0):
// it is a light mote of its own (light_mote.gdshader, drawn over the shell at the murkling's place, never stretched),
// the same as a lumen's, so a murkling whose shell is not seen looks like one.
shader_type spatial;
render_mode unshaded, blend_mix, cull_back, depth_draw_never, shadows_disabled, fog_disabled;

uniform float outline = 0.4;
uniform float outline_bright = 0.62;
global uniform vec3 reef_grade;

void fragment() {
	float facing = max(dot(normalize(NORMAL), VIEW), 0.0);
	float sil = 1.0 - smoothstep(0.8, 2.0, facing / max(fwidth(facing), 1e-4));
	ALBEDO = reef_grade / max(max(reef_grade.r, max(reef_grade.g, reef_grade.b)), 1e-3) * outline_bright * outline * sil;
	ALPHA = 1.0;
}
