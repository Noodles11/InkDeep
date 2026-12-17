// A murkling drinking her light (0.155.0; BlightView.DrawRubyMurkling): a tube from it to her, flat on her plane. Its
// wall is a ray of black specks of ink streaming from the murkling to her; down its middle a thinner line of specks of
// her light streams the other way, into the murkling. Both are ordered-dithered (a 4x4 Bayer grid, dither_cell pixels a
// step), never smooth. The quad runs along x from the murkling (UV.x 0) to her (UV.x 1), `len` metres, and across z
// `width` metres; its ends fade in under the murkling's shell and under her.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

#include "res://assets/shaders/murk_tube_shared.gdshaderinc"
