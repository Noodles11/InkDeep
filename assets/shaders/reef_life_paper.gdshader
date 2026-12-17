shader_type spatial;
render_mode cull_disabled;

uniform vec4 paint : source_color = vec4(1.0);
uniform sampler2D paint_texture : source_color, hint_default_white;
uniform vec3 glow : source_color = vec3(0.0);
uniform float glow_energy = 0.0;
uniform float rough = 0.96;
uniform bool unlit = false;
uniform bool planar = true;
uniform bool foliage = false;
instance uniform vec4 foliage_portal = vec4(0.0);
global uniform float paper_sheet_parallax;

#include "res://assets/shaders/level_frame.gdshaderinc"

varying vec3 world_pos;

void vertex() {
	if (planar) VERTEX = vec3(VERTEX.x, CUSTOM0.x, VERTEX.y);
	if (foliage && paper_sheet_parallax > 0.0) {
		vec3 anchor = MODEL_MATRIX[3].xyz;
		float depth = clamp(reef_plane_y - anchor.y, -reef_view.y, reef_view.x);
		float scale = paper_sheet_parallax / (paper_sheet_parallax + depth);
		vec2 shift = (MAIN_CAM_INV_VIEW_MATRIX[3].xz - anchor.xz) * (1.0 - scale);
		VERTEX += mat3(inverse(MODEL_MATRIX)) * vec3(shift.x, 0.0, shift.y);
	}
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	if (foliage && lf_portal_cut(world_pos, FRAGCOORD.xy, foliage_portal)) discard;
	vec3 colour = paint.rgb * texture(paint_texture, UV).rgb;
	ALBEDO = unlit ? vec3(0.0) : colour;
	EMISSION = unlit ? colour : glow * glow_energy;
	ROUGHNESS = rough;
	SPECULAR = unlit ? 0.0 : 0.5;
}
