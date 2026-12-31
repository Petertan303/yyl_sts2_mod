shader_type canvas_item;

// 逆生三重阶段：0.0 = 常态，1.0 = 逆生一重（皮肉炁化），2.0 = 逆生二重（通体玉白），3.0 = 逆生三重（先天一炁灵体）
uniform float stage : hint_range(0.0, 3.0) = 0.0;
// 转变瞬间的全身白炁强光脉冲（1.0 -> 0.0）
uniform float flash : hint_range(0.0, 1.0) = 0.0;
// 转变瞬间自下而上扫过身体的光带位置（UV.y: 1.2 -> -0.2）
uniform float wave_pos : hint_range(-0.4, 1.4) = -0.4;

float hash21(vec2 p) {
    p = fract(p * vec2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}

float noise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = hash21(i);
    float b = hash21(i + vec2(1.0, 0.0));
    float c = hash21(i + vec2(0.0, 1.0));
    float d = hash21(i + vec2(1.0, 1.0));
    return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

void fragment() {
    vec2 uv = UV;

    // 逆生三重：轻微向上飘散的气雾 UV 扰动（越靠近边缘/上部越灵动）
    float s3 = clamp(stage - 2.0, 0.0, 1.0);
    if (s3 > 0.001) {
        float n = noise(vec2(uv.x * 12.0, uv.y * 10.0 + TIME * 1.8));
        float drift = (n - 0.5) * 0.008 * s3;
        uv.x += drift;
        uv.y += (noise(vec2(uv.x * 9.0 + 3.1, uv.y * 9.0 + TIME * 2.2)) - 0.5) * 0.004 * s3;
    }

    vec4 tex = texture(TEXTURE, uv);
    float a = tex.a;

    // 边缘检测：用于生成外轮廓白炁光晕与三重灵体发光边
    vec2 px = TEXTURE_PIXEL_SIZE * (1.8 + 0.8 * s3);
    float a_up = texture(TEXTURE, uv + vec2(0.0, -px.y)).a;
    float a_dn = texture(TEXTURE, uv + vec2(0.0,  px.y)).a;
    float a_lt = texture(TEXTURE, uv + vec2(-px.x, 0.0)).a;
    float a_rt = texture(TEXTURE, uv + vec2( px.x, 0.0)).a;
    float neighbor_max = max(max(a_up, a_dn), max(a_lt, a_rt));
    float neighbor_min = min(min(a_up, a_dn), min(a_lt, a_rt));

    // 内轮廓边缘（角色自身边界像素）与外溢柔光（角色外侧透明像素）
    float inner_edge = a * (1.0 - neighbor_min);
    float outer_halo = (1.0 - a) * neighbor_max;

    // 流动仙气噪波（自下而上缓慢升腾）
    float qi_flow = noise(vec2(uv.x * 8.0, uv.y * 7.0 + TIME * 1.4));
    float qi_flow2 = noise(vec2(uv.x * 15.0 + 5.2, uv.y * 12.0 + TIME * 2.4));
    float wisps = smoothstep(0.32, 0.85, qi_flow * 0.65 + qi_flow2 * 0.35);

    vec3 col = tex.rgb;
    float lum = dot(col, vec3(0.299, 0.587, 0.114));

    // ---- 阶段 1：逆生一重（皮肉炁化 —— 轻度去饱和 + 冷白提亮）----
    float s1 = clamp(stage, 0.0, 1.0);
    // 保留暗部轮廓/黑面层次（lum 低时少提亮），中亮部向冷玉白靠拢
    float mid_mask = smoothstep(0.08, 0.55, lum);
    vec3 col_s1 = mix(col, vec3(lum * 1.08 + 0.16) * vec3(0.92, 0.98, 0.96), 0.62 * mid_mask);
    col_s1 += vec3(0.85, 0.96, 1.0) * inner_edge * 0.18 * (0.6 + 0.4 * wisps);

    // ---- 阶段 2：逆生二重（通体玉白 —— 全身雪白化 + 流动仙气描边）----
    float s2 = clamp(stage - 1.0, 0.0, 1.0);
    vec3 jade_white = mix(vec3(0.22, 0.27, 0.31), vec3(0.96, 0.99, 1.0), smoothstep(0.04, 0.58, lum));
    vec3 col_s2 = mix(col_s1, jade_white, s2);
    col_s2 += vec3(0.88, 0.97, 1.0) * inner_edge * 0.38 * s2 * (0.55 + 0.45 * wisps);

    // ---- 阶段 3：逆生三重（先天一炁灵体 —— 半透明青白光体 + 折痕高亮发光）----
    // 类似概念图第三排第 3~4 格：内部微暗青灰透光，边缘与亮部衣褶呈现纯白仙气辉光
    vec3 spirit_base = mix(vec3(0.46, 0.57, 0.66), vec3(0.94, 0.98, 1.0), smoothstep(0.10, 0.72, lum));
    float rim_glow = clamp(inner_edge * 1.35 + wisps * 0.28, 0.0, 1.0);
    vec3 col_s3 = mix(spirit_base, vec3(0.96, 0.99, 1.0), rim_glow * 0.78);
    // 轻微通透感 + 呼吸脉动
    float breath = 0.92 + 0.08 * sin(TIME * 2.8);
    float spirit_alpha = a * mix(1.0, mix(0.70, 0.94, rim_glow) * breath, s3);

    vec3 final_rgb = mix(col, col_s1, s1);
    final_rgb = mix(final_rgb, col_s2, s2);
    final_rgb = mix(final_rgb, col_s3, s3);

    // 外轮廓升腾白炁光晕（一重微弱 -> 二重明显 -> 三重缭绕发光）
    float halo_strength = (s1 * 0.22 + s2 * 0.28 + s3 * 0.55) * (0.55 + 0.45 * wisps);
    vec3 halo_col = mix(vec3(0.88, 0.97, 0.95), vec3(0.84, 0.95, 1.0), s3);
    float out_alpha = max(spirit_alpha, outer_halo * halo_strength);
    final_rgb = mix(halo_col, final_rgb, clamp(spirit_alpha / max(out_alpha, 0.0001), 0.0, 1.0));

    // 转变瞬间的自下而上扫光带 + 全身白炁闪耀
    float band = exp(-pow((uv.y - wave_pos) * 7.5, 2.0)) * a;
    float burst = clamp(band * 1.1 + flash * 0.65 * a, 0.0, 1.0);
    final_rgb = mix(final_rgb, vec3(0.96, 0.99, 1.0), burst);

    COLOR = vec4(final_rgb, out_alpha) * COLOR;
}
