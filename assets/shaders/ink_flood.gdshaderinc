// The ink overlay under a menu (0.282.0): the edges' blur and dark flood in to the middle like spilled ink, its front
// wavering, till the whole picture is under it at 1. How far a screen point lies under it (0..1). Shared by the game's
// frame pass (passage_frame, TopDownMain.StepMenu) and the title's slots (ink_overlay, 0.297.0).
#ifndef INK_FLOOD_INC
#define INK_FLOOD_INC
float ink_flood(vec2 uv, vec2 pixel_size, float overlay) {
	if (overlay <= 0.0) return 0.0;
	vec2 from_middle = (uv - 0.5) * vec2(pixel_size.y / pixel_size.x, 1.0);
	float angle = atan(from_middle.y, from_middle.x);
	float front = mix(1.15, -0.35, overlay) + 0.05 * sin(angle * 5.0 + 1.3) + 0.035 * sin(angle * 11.0 - 0.7) + 0.02 * sin(angle * 23.0 + 2.1);
	return smoothstep(front, front + 0.3, length(from_middle));
}

// The blur (a mip level) where the picture is out of focus (defocus) and under the flood, and the dark the flood lays on.
float ink_flood_lod(float defocus, float flood, vec2 pixel_size) {
	return log2(1.0 + 36.0 / (900.0 * pixel_size.y) * defocus) + 1.5 * flood;
}
const float INK_FLOOD_DARK = 0.55;
#endif
