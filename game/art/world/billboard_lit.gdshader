shader_type spatial;
render_mode cull_disabled, depth_draw_opaque;

uniform sampler2D tex : source_color, filter_nearest_mipmap_anisotropic;
uniform float wrap_up = 0.50;

void vertex() {
	float sx = length(MODEL_MATRIX[0].xyz);
	float sy = length(MODEL_MATRIX[1].xyz);
	float sz = length(MODEL_MATRIX[2].xyz);
	vec3 right = normalize(cross(vec3(0.0, 1.0, 0.0), INV_VIEW_MATRIX[2].xyz));
	vec3 up_dir = vec3(0.0, 1.0, 0.0);
	vec3 forward = normalize(cross(right, up_dir));
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(
		vec4(right * sx, 0.0),
		vec4(up_dir * sy, 0.0),
		vec4(forward * sz, 0.0),
		MODEL_MATRIX[3]
	);
	MODELVIEW_NORMAL_MATRIX = mat3(MODELVIEW_MATRIX);
}

void fragment() {
	vec4 c = texture(tex, UV);
	if (c.a < 0.5) discard;
	ALBEDO = c.rgb;
	vec3 up_view = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz);
	NORMAL = normalize(mix(FRONT_FACING ? NORMAL : -NORMAL, up_view, wrap_up));
	BACKLIGHT = c.rgb * 0.65;
	ROUGHNESS = 0.92;
	SPECULAR = 0.10;
}
