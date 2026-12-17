// Overhead boss surfaces carry their height alongside their 2D position.
#ifdef BOSS_PAPER_MATERIAL
uniform bool paper_boss = false;
#else
instance uniform bool paper_boss = false;
#endif

vec3 boss_position(vec3 vertex_position, float height) {
	return paper_boss ? vec3(vertex_position.x, height, vertex_position.y) : vertex_position;
}
