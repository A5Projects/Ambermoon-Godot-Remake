shader_type spatial;
render_mode cull_disabled;

uniform sampler2D artwork : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform bool cutout = false;
uniform bool planted_ground = false;
uniform sampler2D planting_mask : filter_linear, repeat_disable;
uniform sampler2D mossy_street : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec2 ground_size = vec2(31.0);
varying vec3 world_pos;
varying vec3 world_normal;

void vertex() {
    world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    world_normal = normalize(MODEL_NORMAL_MATRIX * NORMAL);
}

void fragment() {
    vec2 dims = vec2(textureSize(artwork, 0));
    vec2 p = UV * dims - 0.5;
    vec2 foot = clamp(fwidth(p), vec2(0.0001), vec2(1.0));
    vec2 t = clamp((fract(p) - 0.5) / foot + 0.5, 0.0, 1.0);
    vec2 sample_uv = (floor(p) + 0.5 + t) / dims;
    vec2 ddx = dFdx(UV);
    vec2 ddy = dFdy(UV);
    vec4 ink = textureGrad(artwork, sample_uv, ddx, ddy);
    if (planted_ground) {
        float moss = texture(planting_mask, world_pos.xz / ground_size).r;
        ink.rgb = mix(ink.rgb, textureGrad(mossy_street, sample_uv, ddx, ddy).rgb, moss);
    }
    if (cutout && ink.a < 0.5) discard;

    vec3 art = ink.rgb;
    float rough = cutout ? 0.96 : 0.86;
    float spec = cutout ? 0.08 : 0.30;

    if (!cutout) {
        // Subtle architectural contact AO & lower-wall ground-damp breakup
        float vao = COLOR.r;
        AO = vao;
        AO_LIGHT_AFFECT = 0.35;
        art *= mix(1.0, vao, 0.14);

        if (abs(world_normal.y) < 0.5) {
            float damp = 1.0 - smoothstep(0.0, 0.22, world_pos.y);
            art *= 1.0 - 0.045 * damp;
            rough = clamp(rough + 0.06 * damp, 0.45, 0.98);
        }

        // Gentle artwork-aligned luminance micro-normal so sunlight and firelight
        // catch painted brick seams, stone relief, and timber bevels.
        float near_fade = 1.0 - smoothstep(4.5, 11.5, distance(CAMERA_POSITION_WORLD, world_pos));
        if (near_fade > 0.01 && dims.x >= 16.0 && dims.y >= 16.0) {
            vec2 step_uv = 1.0 / dims;
            vec3 luma = vec3(0.299, 0.587, 0.114);
            float hL = dot(textureGrad(artwork, sample_uv - vec2(step_uv.x, 0.0), ddx, ddy).rgb, luma);
            float hR = dot(textureGrad(artwork, sample_uv + vec2(step_uv.x, 0.0), ddx, ddy).rgb, luma);
            float hU = dot(textureGrad(artwork, sample_uv - vec2(0.0, step_uv.y), ddx, ddy).rgb, luma);
            float hD = dot(textureGrad(artwork, sample_uv + vec2(0.0, step_uv.y), ddx, ddy).rgb, luma);
            vec2 slope = clamp(vec2(hL - hR, hU - hD) * 1.45, vec2(-0.45), vec2(0.45));
            NORMAL_MAP = vec3(slope * 0.5 + 0.5, 1.0);
            NORMAL_MAP_DEPTH = 0.36 * near_fade;
        }
    }

    ALBEDO = art;
    ROUGHNESS = rough;
    SPECULAR = spec;
}
