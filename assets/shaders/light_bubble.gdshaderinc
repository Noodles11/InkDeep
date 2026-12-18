#ifndef LIGHT_BUBBLE_INC
#define LIGHT_BUBBLE_INC

// (0.350.0) The bubble of light she swims in: the reef's sheets under her plane and over it show only round her (d: metres
// from her across her plane), fading out softly beyond BUBBLE_IN to nothing at BUBBLE_OUT; their outlines fade more
// slowly, out to BUBBLE_LINE_OUT. Her plane's own rock is always drawn. (passage_frame over her, topdown_post_shared and
// paper_water under her.)
const float BUBBLE_IN = 2.5, BUBBLE_OUT = 9.0, BUBBLE_LINE_OUT = 12.0;
float light_bubble(float d) { float t = smoothstep(BUBBLE_IN, BUBBLE_OUT, d); return 1.0 - t * t * (3.0 - 2.0 * t); }
float light_bubble_line(float d) { float t = smoothstep(BUBBLE_IN, BUBBLE_LINE_OUT, d); return 1.0 - t * t * (3.0 - 2.0 * t); }

#endif
