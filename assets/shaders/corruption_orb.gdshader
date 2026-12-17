// Corrupted bodies (docs/CORRUPTION.md): a murkling, a Blightroot's ink sac, a murkling's throw, the boss's crust. A
// wobbling membrane of darkness, matte and rubbery, tacky to look at (a soft broad sheen, no polish, a fine dimpled
// skin), with a soft cold violet rim (or its kind's own colour: skin); inside, a dim stolen ember (ember 0 for none).
// worn: her light's outline, kept round it while its corruption is not full (0 none → 1 all but freed), the thicker
// the less corruption it has left; hit flashes it brighter for a moment as her light strikes.
// swell inflates it (a sac's telegraph); fade dissolves it (a burst). A murkling's throw: pull bends it back away from
// aim like a drawn slingshot (−1), then lunges it forward (+1); bud swells the piece it throws out of its front.
// A throw itself: drip draws its back out into the neck it is pinching off from (1 → 0 as it parts).
// Her light burns it where it falls on it (her_burn.gdshaderinc).
shader_type spatial;
render_mode cull_back, shadows_disabled;

#include "res://assets/shaders/corruption_orb_shared.gdshaderinc"
