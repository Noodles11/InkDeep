shader_type spatial;
render_mode cull_disabled, shadows_disabled, ambient_light_disabled;
uniform sampler2D sheet_depth : filter_nearest, repeat_disable;
global uniform float reef_plane_y;
global uniform vec2 reef_view;
void vertex() {
    POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}
void fragment() {
    vec4 sheet = texture(sheet_depth, SCREEN_UV);
    if (sheet.a < 0.5) discard;
    float height = reef_plane_y + (sheet.b - sheet.r) * reef_view.x;
    float view_z = (height - INV_VIEW_MATRIX[3].y) / INV_VIEW_MATRIX[2].y;
    vec4 clip = PROJECTION_MATRIX * vec4(0.0, 0.0, view_z, 1.0);
    DEPTH = clip.z / clip.w;
    NORMAL = normalize(VIEW_MATRIX[1].xyz);
    ROUGHNESS = 0.0;
    SPECULAR = 0.0;
    ALBEDO = vec3(0.01, 0.04, 0.045);
}
