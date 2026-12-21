#ifndef BEAM_REACH_INC
#define BEAM_REACH_INC

// (0.380.0) Her beam's light by how far it has gone before it falls on something (reach: that distance over the beam's
// range, 0 at her bell, 1 at its end), as real light does: close to her bell it is bright and tight, far off spread
// out, weaker and softer at its edges, still seen. Smooth all the way. The water, the rock, the walls her beam meets
// and the bodies it lights all take it (reef_beam_sample, her_burn's hb_beam).
float beam_reach_power(float reach) {
	return mix(0.42, 1.7, exp(-3.2 * clamp(reach, 0.0, 1.0)));
}
// How spread it is (0 tight .. 1 spread): its edge softens toward the cone's middle the further it has gone.
float beam_reach_spread(float reach) {
	return smoothstep(0.12, 1.0, clamp(reach, 0.0, 1.0));
}

#endif
