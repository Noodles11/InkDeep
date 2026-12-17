// A defeated creature's ink shell breaking apart (ShatterView): Voronoi shards flung out from where it was, slowed by
// the water, tumbling and sinking a little, their fresh fracture faces glowing with her light a moment, each shard then
// dithered away (a 4x4 ordered dither, its own moment). Everything moves here: the CPU sets only `age`. The lumen it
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
