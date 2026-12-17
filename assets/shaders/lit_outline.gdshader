shader_type spatial;
// A pickup's outline where her light falls on it (0.204.0, shells and pearls): its own hull grown by width metres, drawn
// in the lumen bar's purple only outside its silhouette (the stencil its own shader marks, nautilus and pearl), as strong
// as her light on it (instance `lit`, 0..1).
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
stencil_mode read, compare_not_equal, 1;

uniform vec3 outline_color : source_color = vec3(0.65, 0.32, 0.96);
uniform float width = 0.06;
instance uniform float lit = 0.0;
instance uniform bool paper_scenery : instance_index(2) = false;

void vertex() {
	if (paper_scenery) VERTEX = vec3(VERTEX.x, CUSTOM0.x, VERTEX.y);
	vec4 v = MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
	v.xyz += normalize((MODELVIEW_MATRIX * vec4(NORMAL, 0.0)).xyz) * width * step(0.001, lit);
	POSITION = PROJECTION_MATRIX * v;
}

void fragment() {
	if (lit <= 0.001) discard;
	ALBEDO = outline_color;
	ALPHA = smoothstep(0.0, 0.3, lit);
}
