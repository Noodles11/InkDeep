// (0.285.0) A sheet over her plane is a faint veil, added into the canvas's green (her plane's rock keeps its 1 there,
// the veils stay under 0.5 over it) with nothing else touched: deeper in the rock it is denser, its edge softer the
// higher the sheet lies (as if out of focus), and fainter too, so only the rock overhead's shape shows (passage_frame).
shader_type canvas_item;
render_mode unshaded, blend_premul_alpha;
#include "res://assets/shaders/reef_density.gdshaderinc"
uniform sampler2D density_field : filter_nearest, repeat_disable;
global uniform float reef_plane_y;
global uniform vec2 reef_view;
uniform float subdivisions = 4.0;
const float SHEET_VEIL = 0.04;
const float SHEET_LINE = 0.5;
varying vec3 grid_point;
void vertex() {
    grid_point = vec3(VERTEX.x * 0.5, round(UV.x) / subdivisions, VERTEX.y * 0.5);
}
void fragment() {
    float depth_fraction = 2.0 * COLOR.a - 1.0;
    float tile_y = reef_plane_y - depth_fraction * reef_view.x + grid_point.y * REEF_VERTICAL_CELL;
    float density = reef_section_density_smooth(density_field, grid_point, tile_y);
    float slope = max(fwidth(density), 1e-5); // (Before the discard: derivatives need the whole quad.)
    if (density <= 0.0) discard;
    float high = clamp(-depth_fraction, 0.0, 1.0);
    // (0.338.0) A sheet that has just risen past her plane comes in over its first step (1.75 m of the 18) instead of
    // at once, so a dive lifts the sheets through her plane without a pop each step.
    float rise = smoothstep(0.0, 0.097, high);
    float veil = rise * SHEET_VEIL * (1.0 - 0.55 * high) * smoothstep(0.0, 0.2 + 2.6 * high, density);
    // (0.338.0) Its shoreline, a line about 1.5 px wide along the contour, half seen and fading out toward the top of
    // the stack so no sheet pops as it leaves the view. Added to red and blue alike: every reader takes their
    // difference (the depth), and min(r, b) is 0 under it, so passage_frame reads the line back as that minimum.
    // (0.350.0) The higher the sheet, the thinner its line (half as wide at the top of the stack).
    float width = mix(1.0, 0.5, high);
    float line = rise * SHEET_LINE * (1.0 - high) * (1.0 - smoothstep(0.8 * width, 1.6 * width, density / slope));
    // (Premultiplied with no alpha: the green is added, the depth in red and alpha kept.)
    COLOR = vec4(line, veil, line, 0.0);
}
