shader_type spatial;
render_mode specular_schlick_ggx;

uniform vec4 crystal_color : source_color = vec4(0.25, 0.85, 1.0, 1.0);
uniform float pulse_speed = 2.6;
uniform float glow_energy = 2.2;

void fragment() {
	float pulse = 0.75 + 0.25 * sin(TIME * pulse_speed);
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.2);
	ALBEDO = crystal_color.rgb;
	ROUGHNESS = 0.15;
	METALLIC = 0.2;
	EMISSION = crystal_color.rgb * (glow_energy * pulse + rim * 1.4);
}
