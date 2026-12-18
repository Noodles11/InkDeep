uniform sampler2D ground_surface : filter_nearest, repeat_disable;
uniform vec2 ground_zero;
uniform vec2 ground_right;
uniform vec2 ground_down;
uniform vec2 ground_height;
uniform vec4 sheet_rect = vec4(0.0, 0.0, 1.0, 1.0);
uniform vec2 sheet_sample_origin;
uniform vec2 sheet_sample_x = vec2(1.0, 0.0);
uniform vec2 sheet_sample_y = vec2(0.0, 1.0);

void vertex() {
	vec2 screen = mix(sheet_rect.xy, sheet_rect.zw, UV);
	float depth = 1.0;
#ifdef PAPER_CAP_RECEIVER
	// All cap vertices are on the same plane. Fixed depth lets the opaque terrain reject covered pixels early.
	float plane_y = ground_height.x + ground_height.y * 0.5;
	float view_z = (plane_y - INV_VIEW_MATRIX[3].y) / INV_VIEW_MATRIX[2].y;
	vec4 clip = PROJECTION_MATRIX * vec4(0.0, 0.0, view_z, 1.0);
	depth = clip.z / clip.w;
#endif
	POSITION = vec4(screen * 2.0 - 1.0, depth, 1.0);
}

vec4 paper_sheet_surface(vec2 screen_uv) {
	return texture(ground_surface, sheet_sample_origin + sheet_sample_x * screen_uv.x + sheet_sample_y * screen_uv.y);
}

vec3 paper_sheet_position(vec2 screen_uv, float height) {
	vec2 xz = ground_zero + ground_right * screen_uv.x + ground_down * screen_uv.y;
	return vec3(xz.x, ground_height.x + height * ground_height.y, xz.y);
}
