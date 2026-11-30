// Cofre de la llave maestra: el cuerpo oscuro pasa a morado y los detalles dorados se mantienen.
shader_type canvas_item;

uniform float gold_threshold : hint_range(0.0, 1.0) = 0.42;  // brillo desde el que un pixel cuenta como dorado

void fragment() {
	vec4 c = texture(TEXTURE, UV);
	float lum = dot(c.rgb, vec3(0.299, 0.587, 0.114));
	vec3 purple = vec3(lum * 1.15, lum * 0.55, lum * 1.7);
	float gold = smoothstep(gold_threshold - 0.04, gold_threshold + 0.04, lum);
	COLOR = vec4(mix(purple, c.rgb, gold), c.a);
}
