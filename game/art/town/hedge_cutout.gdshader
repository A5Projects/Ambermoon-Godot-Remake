shader_type spatial;
render_mode cull_disabled;

uniform sampler2D artwork : source_color, hint_default_white, filter_linear_mipmap_anisotropic, repeat_disable;
#include "res://assets/cellar/pixel_surface.gdshaderinc"
