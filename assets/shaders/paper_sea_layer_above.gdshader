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
const float SHEET_VEIL = 0.1;
const float SHEET_LINE = 0.5;
// (0.363.0) The fog's grain over a sheet over her plane (as reef_fog_speck under it): GRAIN_CELL mesh units (about as fine as under it) specks fixed to the sheet,
// 12% of its cells just over her plane thinning to 3% at the top of the stack; its share of the water's colour in the
// blue (passage_frame lays it).
const float GRAIN_CELL = 0.045;
varying vec3 grid_point;
varying vec2 sheet_at;
void vertex() {
    grid_point = vec3(VERTEX.x * 0.5, round(UV.x) / subdivisions, VERTEX.y * 0.5);
    sheet_at = VERTEX;
}
float grain_hash(vec2 p) {
    vec3 q = fract(vec3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return fract((q.x + q.y) * q.z);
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
    float veil = SHEET_VEIL * (1.0 - 0.55 * high) * smoothstep(0.0, 0.2 + 2.6 * high, density);
    // (0.338.0) Its shoreline, a line about 1.5 px wide along the contour, half seen, a little fainter the higher it lies.
    // (0.350.0) The higher the sheet, the thinner its line (half as wide at the top of the stack).
    float width = mix(1.0, 0.5, high);
    float line = SHEET_LINE * mix(1.0, 0.6, high) * (1.0 - smoothstep(0.8 * width, 1.6 * width, density / slope));
    // (Premultiplied: over its first step it fades in over what it covers, then replaces it; near the top of the stack
    // it fades out again, uncovering the sheet under it, so none pops as it leaves the view.)
    // (0.369.0: its edge smoothed over a pixel, as the whole sheet is now filled out of her bubble.)
    float cover = rise * (1.0 - smoothstep(0.8, 1.0, high)) * smoothstep(0.0, 1.0, density / slope);
    vec2 cell = floor(sheet_at / GRAIN_CELL);
    // (0.364.0) Only a touch over her plane: 3% of the cells just over it to 1% at the top, 15-30% seen.
    float grain = grain_hash(cell) < mix(0.03, 0.01, high) ? mix(0.15, 0.3, grain_hash(cell + 71.3)) : 0.0;
    // (0.366.0-0.378.0 the minimap's hatching lay just inside its rock; (0.379.0) no longer over her plane.)
    // (0.369.0) The blue is the sheet's height over her plane (0 to 1 at 18 m), everywhere it has rock: passage_frame
    // fills it in its colour and strokes its line in the colour of the sheet under it.
    // Its grain moves to the red, as -(1 + 10 × its share) (the canvas keeps values under 0,
    // not over 1; a pixel holds a stroke or a speck, not both).
    float red = line > 0.0 ? line : (grain > 0.0 ? -1.0 - 10.0 * grain : 0.0);
    // (0.378.0) The green, no longer drawn as a veil (only its presence counts: shadow, under the rock), carries the
    // rock's texture on its own sheet (rock_texture), 0.02 + 0.98 × it, for passage_frame's fill.
    COLOR = vec4(red, veil > 0.0 ? 0.02 + 0.98 * rock_texture(sheet_at) : 0.0, high, 1.0) * cover;
}
