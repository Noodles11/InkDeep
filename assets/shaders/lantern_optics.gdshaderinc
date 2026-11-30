#ifndef LANTERN_OPTICS_INC
#define LANTERN_OPTICS_INC

// Unpolarized dielectric interface. eta is the transmitted index divided by the incident index.
float optics_fresnel(float cosine, float eta) {
	float ci = clamp(cosine, 0.0, 1.0);
	float sin2 = (1.0 - ci * ci) / (eta * eta);
	if (sin2 >= 1.0) return 1.0;
	float ct = sqrt(1.0 - sin2);
	float rs = (ci - eta * ct) / max(ci + eta * ct, 0.0001);
	float rp = (eta * ci - ct) / max(eta * ci + ct, 0.0001);
	return 0.5 * (rs * rs + rp * rp);
}

vec3 optics_transmission(vec3 extinction, float metres) {
	return exp(-extinction * max(metres, 0.0));
}

#endif
