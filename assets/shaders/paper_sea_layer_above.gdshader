// (0.285.0) A sheet over her plane is a faint veil: deeper in the rock it is denser, its edge softer the higher the sheet
// lies (as if out of focus), and fainter too, so only the rock overhead's shape shows (passage_frame).
// (0.355.0) On a canvas of its own (PaperSeaCanvas._aboveCanvas): its veil in the green, its shoreline in the red, and
// it covers the sheets under it (drawn before it) wherever it has rock, so under a massif only the highest sheet's
// outline shows and a lower one's only where it sticks out past it.
shader_type canvas_item;
render_mode unshaded, blend_premul_alpha;
#include "res://assets/shaders/reef_density.gdshaderinc"
#include "res://assets/shaders/rock_texture.gdshaderinc"
uniform sampler2D density_field : filter_nearest, repeat_disable;
global uniform float reef_plane_y;
global uniform vec2 reef_view;
uniform float subdivisions = 4.0;
// (0.390.0) The sheet's place in its band (in sheets), the tile's whole quad cut to it here (PaperSeaCanvas._over).
instance uniform float free_sheet = -1.0;
// (0.396.0) Where the tile lies (metres) and the sheet's seed, for its blotches.
instance uniform vec2 tile_at;
instance uniform float sheet_seed;
const float SHEET_VEIL = 0.1;
const float SHEET_LINE = 0.5;
varying vec3 grid_point;
varying vec2 sheet_at;
void vertex() {
    grid_point = vec3(VERTEX.x * 0.5, round(UV.x) / subdivisions, VERTEX.y * 0.5);
    sheet_at = VERTEX;
}
void fragment() {
    float depth_fraction = 2.0 * COLOR.a - 1.0;
    vec3 point = free_sheet >= 0.0 ? vec3(grid_point.x, free_sheet / subdivisions, grid_point.z) : grid_point;
    float tile_y = reef_plane_y - depth_fraction * reef_view.x + point.y * REEF_VERTICAL_CELL;
    float density = reef_section_density_smooth(density_field, point, tile_y);
    float slope = max(fwidth(density), 1e-5); // (Before the discard: derivatives need the whole quad.)
    if (density <= 0.0) discard;
    float high = clamp(-depth_fraction, 0.0, 1.0);
    // (0.338.0) A sheet that has just risen past her plane comes in over its first step (1.75 m of the 18) instead of
    // at once, so a dive lifts the sheets through her plane without a pop each step.
    float rise = smoothstep(0.0, 0.097, high);
    float veil = SHEET_VEIL * (1.0 - 0.55 * high) * smoothstep(0.0, 0.2 + 2.6 * high, density);
    // (0.338.0) Its shoreline, a line about 1.5 px wide along the contour, half seen, a little fainter the higher it lies.
    // (0.350.0) The higher the sheet, the thinner its line (half as wide at the top of the stack).
    float width = mix(1.0, 0.5, high);
    float line = SHEET_LINE * mix(1.0, 0.6, high) * (1.0 - smoothstep(0.8 * width, 1.6 * width, density / slope));
    // (Premultiplied: over its first step it fades in over what it covers, then replaces it; near the top of the stack
    // it fades out again, uncovering the sheet under it, so none pops as it leaves the view.)
    // (0.369.0: its edge smoothed over a pixel, as the whole sheet is now filled out of her bubble.)
    // (0.394.0: no fade at the top of the stack: only ReefStreamer.OverSheets sheets, all well under reef_view.x.)
    float cover = rise * smoothstep(0.0, 1.0, density / slope);
    // (0.363.0-0.388.0 its grain, specks on the rock: (0.389.0) none on rock.)
    // (0.366.0-0.378.0 the minimap's hatching lay just inside its rock; (0.379.0) no longer over her plane.)
    // (0.369.0) The blue is the sheet's height over her plane (0 to 1 at 18 m), everywhere it has rock: passage_frame
    // fills it in its colour and strokes its line in the colour of the sheet under it.
    float red = max(line, 0.0);
    // (0.378.0) The green, no longer drawn as a veil (only its presence counts: shadow, under the rock), carries the
    // rock's texture on its own sheet (rock_texture), 0.02 + 0.98 × it, for passage_frame's fill. (0.396.0) Its blotches
    // (rock_blotch, a mask passage_frame dithers by), fixed to the world and its own on each sheet.
    COLOR = vec4(red, veil > 0.0 ? 0.02 + 0.98 * rock_blotch(sheet_at + tile_at, sheet_seed) : 0.0, high, 1.0) * cover;
}
