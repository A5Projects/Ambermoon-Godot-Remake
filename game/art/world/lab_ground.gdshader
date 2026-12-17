shader_type spatial;
render_mode cull_disabled;

uniform sampler2D artwork : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec2 tiling = vec2(1.0, -1.0);
uniform vec2 uv_offset = vec2(0.0);
uniform vec4 tint : source_color = vec4(1.0);
uniform float normal_depth = 0.78;
uniform float roughness = 0.85;
uniform float specular = 0.34;
uniform bool has_normal_map = true;

varying vec3 world_pos;

void vertex() {
    world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
    vec2 uv = UV * tiling + uv_offset;
    vec2 ddx = dFdx(uv);
    vec2 ddy = dFdy(uv);
    vec3 art = textureGrad(artwork, uv, ddx, ddy).rgb * tint.rgb;

    // Gentle low-frequency stone weathering breakup so large halls and caves stay organic
    float macro = 0.55 * sin(world_pos.x * 0.71 + world_pos.z * 0.53)
                + 0.45 * cos((world_pos.x - world_pos.z) * 0.47);
    art *= 1.0 + 0.032 * macro;

    if (has_normal_map) {
        NORMAL_MAP = textureGrad(normal_tex, uv, ddx, ddy).rgb;
        NORMAL_MAP_DEPTH = normal_depth;
    }

    ALBEDO = art;
    ROUGHNESS = clamp(roughness - 0.03 * macro, 0.45, 0.96);
    SPECULAR = specular;
}
