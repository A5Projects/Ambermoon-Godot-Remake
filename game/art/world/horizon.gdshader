shader_type sky;
uniform vec4 day_tint : source_color = vec4(1.0);
uniform sampler2D ridge : source_color, repeat_enable, filter_nearest;
uniform sampler2D ridge_painted : source_color, repeat_enable, filter_linear;
uniform sampler2D panorama : source_color, repeat_enable, filter_linear;
uniform sampler2D bands : source_color, repeat_enable, filter_nearest;
uniform bool painted;
uniform vec3 camera_axis;
uniform vec3 camera_up;
uniform float pitch_tan;
uniform float fov_tan;
void sky() {
    float azimuth=atan(EYEDIR.x,-EYEDIR.z)/TAU;
    float elevation=asin(clamp(EYEDIR.y,-1.0,1.0));
    if (painted) {
        float t=clamp(elevation/(0.5*PI),0.0,1.0);
        float screen_y=mix(0.985,0.012,pow(t,0.62));
        float horizon_y=1.0-elevation*4.6;
        vec3 clouds=textureLod(panorama,vec2(fract(azimuth+0.16),screen_y),0.0).rgb;
        vec4 mountain=textureLod(ridge_painted,vec2(fract(azimuth*5.0),clamp(horizon_y,0.008,0.992)),0.0);
        COLOR=mix(clouds,mountain.rgb,mountain.a*smoothstep(0.0,0.02,horizon_y));
    } else {
        float projected=dot(EYEDIR,camera_up)/max(0.001,dot(EYEDIR,camera_axis));
        float row=clamp(1.0-(projected+pitch_tan)/fov_tan,0.007,0.993);
        float ridge_start=51.0/72.0;
        float ridge_height=20.0/72.0;
        float sky_row=row>=ridge_start ? 50.0/72.0 : row;
        vec3 col=texture(bands,vec2(0.5,sky_row)).rgb;
        if (row>=ridge_start) {
            float rv=clamp((row-ridge_start)/ridge_height,0.01,0.99);
            vec4 mtn=texture(ridge,vec2(fract(azimuth*4.0),rv));
            col=mix(col,mtn.rgb,mtn.a);
        }
        COLOR=col;
    }
    COLOR *= day_tint.rgb;
}
