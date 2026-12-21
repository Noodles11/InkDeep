// A defeated creature's ink shell burnt out by its freed core (ShatterView, 0.398.0; until then flung apart in shards):
// it stays where it fell, swelling a little, and is dithered away (a 4x4 ordered dither) from its middle out to its
// edge behind a white-hot front of the lumen's light. The CPU sets only `age`. The lumen it
// held is freed at its middle (the model's origin; the sim's speck, ShatterView's flare) and is what lights them: its
// flare, then its glow.
// Each vertex carries its shard's middle (UV: x, z) and the shard's seed and its crack (UV2): 2 on a fracture face; on the
// shell's face 0 at its middle and 1 at its edge, so that face is ink with a hairline of light along its cracks.
shader_type spatial;
// (Drawn in the transparent pass, after the water's post (topdown_post, priority -100), as the corruption's particles
// are: the post would wash the ink in her beam's light. Solid all the same: ALPHA 1, its depth written.)
// (Unshaded: her beam's lights turned the ink white. Its sheen and its glow are its own.)
render_mode unshaded, cull_disabled, shadows_disabled, blend_mix, depth_draw_always, fog_disabled;

#include "res://assets/shaders/shatter_shared.gdshaderinc"
