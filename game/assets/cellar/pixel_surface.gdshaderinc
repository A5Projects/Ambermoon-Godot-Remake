uniform vec2 tiling = vec2(1.0);
uniform vec4 tint : source_color = vec4(1.0);
uniform bool cutout = false;
uniform bool enhanced_lighting = false;

varying vec3 world_pos;
varying vec3 world_normal;

void vertex() {
    world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    world_normal = normalize(MODEL_NORMAL_MATRIX * NORMAL);
}

void fragment() {
    vec2 uv = UV * tiling;
    vec2 dimensions = vec2(textureSize(artwork, 0));
    vec2 texels = uv * dimensions;
    // At close range keep the texel interior flat and blend across one screen
    // pixel at its edge. At distance this becomes ordinary mipmapped filtering.
    vec2 footprint = clamp(fwidth(texels), vec2(0.0001), vec2(1.0));
    vec2 blend = clamp((fract(texels - 0.5) - 0.5) / footprint + 0.5, 0.0, 1.0);
    vec2 sample_uv = (floor(texels - 0.5) + 0.5 + blend) / dimensions;
    vec2 ddx = dFdx(uv);
    vec2 ddy = dFdy(uv);
    vec4 ink = textureGrad(artwork, sample_uv, ddx, ddy);
    if (cutout && ink.a < 0.5) {
        discard;
    }

    vec3 art = ink.rgb * tint.rgb;
    if (enhanced_lighting && !cutout) {
        float vao = COLOR.r;
        AO = vao;
        AO_LIGHT_AFFECT = 0.35;
        art *= mix(1.0, vao, 0.14);

        float rough = abs(world_normal.y) >= 0.5 ? 0.84 : 0.87;
        if (abs(world_normal.y) < 0.5) {
            float damp = 1.0 - smoothstep(0.0, 0.22, world_pos.y);
            art *= 1.0 - 0.045 * damp;
            rough = clamp(rough + 0.05 * damp, 0.45, 0.98);
        }

        float near_fade = 1.0 - smoothstep(4.5, 11.5, distance(CAMERA_POSITION_WORLD, world_pos));
        if (near_fade > 0.01 && dimensions.x >= 16.0 && dimensions.y >= 16.0) {
            vec2 step_uv = 1.0 / dimensions;
            vec3 luma = vec3(0.299, 0.587, 0.114);
            float hL = dot(textureGrad(artwork, sample_uv - vec2(step_uv.x, 0.0), ddx, ddy).rgb, luma);
            float hR = dot(textureGrad(artwork, sample_uv + vec2(step_uv.x, 0.0), ddx, ddy).rgb, luma);
            float hU = dot(textureGrad(artwork, sample_uv - vec2(0.0, step_uv.y), ddx, ddy).rgb, luma);
            float hD = dot(textureGrad(artwork, sample_uv + vec2(0.0, step_uv.y), ddx, ddy).rgb, luma);
            vec2 slope = clamp(vec2(hL - hR, hU - hD) * 1.4, vec2(-0.45), vec2(0.45));
            NORMAL_MAP = vec3(slope * 0.5 + 0.5, 1.0);
            NORMAL_MAP_DEPTH = (abs(world_normal.y) >= 0.5 ? 0.20 : 0.34) * near_fade;
        }
        ALBEDO = art;
        ROUGHNESS = rough;
        SPECULAR = 0.30;
    } else {
        ALBEDO = art;
        ROUGHNESS = 1.0;
        SPECULAR = 0.0;
    }
}
