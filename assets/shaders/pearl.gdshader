// Item pearl in the world (resting in its shell).
shader_type spatial;
// (Marks its silhouette, so lit_outline draws only round it: 0.204.0.)
stencil_mode write, compare_always, 1;

#include "res://assets/shaders/pearl_common.gdshaderinc"
