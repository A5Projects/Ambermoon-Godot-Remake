shader_type canvas_item;
render_mode unshaded;
uniform vec3 ambient=vec3(1);
uniform vec3 light_color=vec3(1.0,.90,.76);
uniform float light_radius=0.0;
uniform vec2 position_tiles;
uniform vec2 view_origin;
uniform float tile_pixels=48.0;
uniform int fire_count;
uniform vec3 fires[32];
uniform float flame_phase;
uniform bool blind;
uniform bool redrawn_surface=false;
uniform vec2 world_origin=vec2(0.0);
uniform int world_kind=0;
uniform float day_factor=1.0;
uniform sampler2D macro_tex : repeat_enable, filter_linear;
uniform sampler2D water_tex : repeat_enable, filter_linear;

void fragment(){
    vec2 p=(SCREEN_UV/SCREEN_PIXEL_SIZE-view_origin)/tile_pixels;

    if(redrawn_surface && COLOR.a > 0.5){
        vec2 wp = p + world_origin;
        vec3 base = COLOR.rgb;
        float mx = max(base.r, max(base.g, base.b));
        float mn = min(base.r, min(base.g, base.b));
        float sat = (mx - mn) / max(mx, 0.001);

        // Smooth continuous water detection (sapphire blue on Lyramion/ForestMoon, emerald teal on Morag)
        float w_blue = smoothstep(0.03, 0.12, base.b - base.r * 1.18) *
                       smoothstep(-0.01, 0.07, base.b - base.g * 1.02) *
                       (1.0 - smoothstep(0.42, 0.66, mx));
        float w_oasis = smoothstep(0.03, 0.10, base.g - base.r * 1.40) *
                        smoothstep(0.03, 0.10, base.b - base.r * 1.30) *
                        (1.0 - smoothstep(0.06, 0.16, abs(base.g - base.b))) *
                        (1.0 - smoothstep(0.32, 0.50, mx));
        float is_water = world_kind == 2 ? w_oasis : w_blue;

        if(is_water > 0.01){
            float t = flame_phase;
            vec3 w1 = texture(water_tex, wp / 5.2 + vec2(t * 0.026, t * 0.012)).rgb;
            vec3 w2 = texture(water_tex, wp / 8.6 + vec2(-t * 0.017, t * 0.021)).rgb;
            float wave_body = ((w1.r + w2.r) * 0.5 - 0.5) * 0.28;
            float crest = clamp(w1.g * 0.68 + w2.g * 0.52 - 0.14, 0.0, 1.0);
            float current = ((w1.b + w2.b) * 0.5 - 0.5) * 0.16;
            vec3 w_col = base * (1.0 + wave_body);
            vec3 current_tint = world_kind == 2 ? vec3(-0.03, 0.09, 0.07) : vec3(-0.02, 0.06, 0.11);
            vec3 crest_tint = world_kind == 2 ? vec3(0.18, 0.34, 0.30) : vec3(0.18, 0.32, 0.44);
            w_col += current_tint * current;
            w_col += crest_tint * crest * (0.35 + 0.65 * day_factor) * 0.55;
            base = mix(base, clamp(w_col, 0.0, 1.0), is_water);
        }

        float is_land = 1.0 - is_water;
        if(is_land > 0.01){
            // Subtle multi-tile macro organic terrain lighting variation
            vec3 m1 = texture(macro_tex, wp / 6.8).rgb - 0.5;
            vec3 m2 = texture(macro_tex, wp / 14.5 + vec2(0.37, 0.61)).rgb - 0.5;
            vec3 mac = (m1 * 0.68 + m2 * 0.42) * 0.5;

            // Warm meadow grass on Lyramion (r > b*1.28 protects Thalion's cool teal cloak!),
            // emerald moss on Forest Moon (world_kind == 1)
            float green_hue = smoothstep(0.02, 0.08, base.g - max(base.r, base.b) * 0.96) * smoothstep(0.14, 0.30, sat);
            float warm_guard = world_kind == 0 ? smoothstep(0.01, 0.06, base.r - base.b * 1.25) : 1.0;
            float is_green = green_hue * warm_guard * (1.0 - smoothstep(0.56, 0.72, mx));

            float is_sand = smoothstep(0.04, 0.14, base.r - base.b) * smoothstep(0.02, 0.12, base.g - base.b) *
                            smoothstep(0.18, 0.34, sat) * (1.0 - green_hue);
            float prop_guard = 1.0 - smoothstep(0.70, 0.90, mx);

            // Multi-tile dappled sunlight on grass/moss and wind ripples on sand
            vec3 green_detail = vec3(mac.r * 0.11, mac.r * 0.15, mac.r * 0.06);

            float sand_scale = world_kind == 2 ? 0.20 : 0.16;
            vec3 sand_detail = vec3(mac.g * sand_scale, mac.g * (sand_scale * 0.88), mac.g * (sand_scale * 0.45));

            // Subtle macro tonal depth on dirt/stone
            float other_land = clamp(1.0 - is_green - is_sand, 0.0, 1.0);
            vec3 earth_detail = vec3(mac.b * 0.07) * other_land;

            base = clamp(base + (green_detail * is_green + sand_detail * is_sand + earth_detail) * prop_guard * is_land, 0.0, 1.0);
        }
        COLOR.rgb = base;
    }

    float r=max(light_radius,.001);
    float falloff=1.0-smoothstep(r*0.45,r,distance(p,position_tiles));
    vec3 pool=mix(ambient,light_color,falloff*step(.01,light_radius));
    vec3 gain=max(ambient,pool);
    for(int i=0;i<32;i++){
        if(i>=fire_count || blind) break;
        float d=distance(p,fires[i].xy);
        float pool=1.0-smoothstep(0.0,fires[i].z*1.15,d);
        pool=pool*pool*(1.4-0.4*pool);
        float warmth=.12+.014*sin(flame_phase*6.2+fires[i].x*1.7)+.008*sin(flame_phase*10.4+fires[i].y*2.1);
        gain+=vec3(1.0,.52,.16)*pool*warmth;
    }
    COLOR.rgb*=gain;
}
