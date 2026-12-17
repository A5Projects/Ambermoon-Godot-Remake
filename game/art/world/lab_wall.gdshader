shader_type spatial;
render_mode cull_disabled;

uniform sampler2D artwork : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_disable;
uniform bool cutout = false;
uniform bool has_normal_map = true;
uniform float normal_depth = 0.72;
uniform float roughness = 0.84;
uniform float specular = 0.30;

void fragment() {
    vec2 ddx = dFdx(UV);
    vec2 ddy = dFdy(UV);
    vec4 tex = textureGrad(artwork, UV, ddx, ddy);
    if (cutout && tex.a < 0.5) discard;

    if (has_normal_map) {
        NORMAL_MAP = textureGrad(normal_tex, UV, ddx, ddy).rgb;
        NORMAL_MAP_DEPTH = normal_depth;
    }

    ALBEDO = tex.rgb * COLOR.rgb;
    ROUGHNESS = roughness;
    SPECULAR = specular;
}
