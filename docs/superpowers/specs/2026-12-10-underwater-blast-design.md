# Underwater blast (0.240.0): short design

**Intent.** Her exploding shots, and explosions in general, should read as an underwater blast: a burst of light, a
bubble of hot air, the water crushing it, and a pressure ring running far. (User request, approved 2026-12-10.)

**Sequence** (one of her exploding shots; scaled by the blast's size):
- 0 ms: flash. Warm white light fills ~1.5x the blast radius, as a real light in the sim's registry: it lights the
  reef with shadows and **reveals creatures like any other light** (user's choice). It is not hers to burn with and
  nothing can drink it.
- 0-90 ms: the bubble, a lens bulge of hot air, swells to the blast radius, its rim shimmering. A thin shock ring
  leaves and runs to ~3.5x the radius.
- 90-200 ms: it holds and trembles; the light stays on.
- 200-260 ms: the pop. The bubble collapses, the light shrinks with it and is gone in a frame.
- After: a small rebound ring and a fizz of tiny bubbles.

**Who gets what.** Grenade bursts and Pistol Shrimp cavitation: everything. The Starburst burst (nearly every shot): a
tiny bubble and pop only, no sim light, no far ring. Corruption's explosions (ink bombs, creature bursts): bubble, pop
and ring, no light (ink never lights); they keep their own ink splashes.

**Performance (synergies: multishot, shotgun pellets, machine gun, Starburst).** At most 4 flash lights in the sim
(a blast near a young one merges into it; past the cap a blast gets no light of its own); at most 8 bubbles in the post
pass (tiny ones dropped first); the far rings share the existing 16-ripple pool; the shader skips pixels outside each
blast.

**Approaches considered.** (1) View-only flash (cheap, but creatures stay hidden): rejected by the user. (2) A sim light
for the flash plus view-side bubble and rings (chosen). (3) A full fluid bubble simulation: far more cost than the look needs.

**Left to the builder.** Exact curves, strengths and colours, tuned by eye in captures.
