shader_type sky;
uniform vec4 day_tint : source_color = vec4(1.0);

uniform sampler2D panorama : source_color, repeat_enable, filter_linear;
uniform sampler2D ridge : source_color, repeat_enable, filter_nearest;
uniform sampler2D ridge_painted : source_color, repeat_enable, filter_linear;
uniform bool has_ridge = false;
uniform bool original = false;
uniform vec3 camera_axis = vec3(0.0,0.0,-1.0);
uniform vec3 camera_up = vec3(0.0,1.0,0.0);
uniform float pitch_tan = 0.0;
uniform float fov_tan = 0.493;

void sky() {
    float azimuth = atan(EYEDIR.x, -EYEDIR.z) / TAU;
    float elevation = asin(clamp(EYEDIR.y, -1.0, 1.0));
    if (original) {
        vec2 dims = vec2(textureSize(panorama, 0));
        // Project the world ray onto the camera's image plane. The classic
        // gradient is horizontal on-screen, at a constant height as you turn.
        float screen_y = dot(EYEDIR,camera_up) / max(0.001,dot(EYEDIR,camera_axis));
        float y = clamp(1.0 - (screen_y + pitch_tan) / fov_tan, 0.00695, 0.99305);
        float ridge_start = 51.0 / 72.0;
        float ridge_height = 20.0 / 72.0;
        float sky_y = has_ridge && y >= ridge_start ? 50.0 / 72.0 : y;
        vec2 uv = (floor(vec2(azimuth * 8.0, sky_y) * dims) + 0.5) / dims;
        vec3 col = texture(panorama, uv).rgb;
        if (has_ridge && y >= ridge_start) {
            float rv = clamp((y - ridge_start) / ridge_height, 0.01, 0.99);
            vec4 mtn = texture(ridge, vec2(fract(azimuth * 4.0), rv));
            col = mix(col, mtn.rgb, mtn.a);
        }
        COLOR = col;
    } else {
        float t = clamp(elevation / (0.5 * PI), 0.0, 1.0);
        float y = mix(0.985, 0.012, pow(t, 0.62));
        vec3 sky_col = textureLod(panorama, vec2(fract(azimuth + 0.16), y), 0.0).rgb;
        if (has_ridge) {
            float horizon_y = 1.0 - elevation * 4.6;
            vec4 mountain = textureLod(ridge_painted, vec2(fract(azimuth * 5.0), clamp(horizon_y, 0.008, 0.992)), 0.0);
            sky_col = mix(sky_col, mountain.rgb, mountain.a * smoothstep(0.0, 0.02, horizon_y));
        }
        COLOR = sky_col;
    }
    COLOR *= day_tint.rgb;
}
