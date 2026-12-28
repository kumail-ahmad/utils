shader_type spatial;
render_mode specular_toon, diffuse_toon;

uniform vec4 base_color : source_color = vec4(0.24, 0.23, 0.28, 1.0);
uniform vec4 moss_color : source_color = vec4(0.18, 0.36, 0.26, 1.0);
uniform float moss_amount : hint_range(0.0, 1.0) = 0.25;
uniform float grain_scale = 2.5;
uniform float rim_strength : hint_range(0.0, 1.5) = 0.3;

varying vec3 world_pos;
varying vec3 world_nrm;

float hash31(vec3 p) {
	p = fract(p * 0.1031);
	p += dot(p, p.yzx + 33.33);
	return fract((p.x + p.y) * p.z);
}

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_nrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	float n = hash31(floor(world_pos * grain_scale));
	float top_mask = smoothstep(0.55, 0.9, world_nrm.y) * moss_amount;
	vec3 col = mix(base_color.rgb * (0.9 + 0.2 * n), moss_color.rgb, top_mask);
	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	ALBEDO = col;
	ROUGHNESS = 0.85;
	EMISSION = vec3(0.06, 0.08, 0.14) * fresnel * rim_strength;
}
