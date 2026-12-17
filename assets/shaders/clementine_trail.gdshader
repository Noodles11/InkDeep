// Clementine's strands: camera-facing ribbons along verlet chains (BellView), two kinds, as a moon jelly's.
//   Oral arms: long ribbons of thin cloth twisting freely in the water — nearly see-through, their ruffled margins
//   glowing steadily, a faint line down their middle.
//   Fibre tentacles: long and hair-thin, like optical fibres — a glowing thread to a coloured tip.
//   (0.279.0: no fringe hairs, and no light pulsing down them: steady.)
//   UV: x along the strand (0 at the bell → 1 at the tip), y across (0..1). UV2.x: 1 oral arm, 2 fibre;
//   UV2.y: the strand's own seed (0..1).
//   COLOR.a: the strand's own opacity (hurt and ink are applied through uniforms); COLOR.r on an oral arm: how face-on
//   its twist is there (1 face-on, 0 edge-on).
shader_type spatial;
render_mode unshaded, cull_disabled, blend_mix, depth_draw_never, depth_test_disabled;

#include "res://assets/shaders/clementine_trail_shared.gdshaderinc"
